using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Management.Automation;
using Sxl;

namespace Sxl.PowerShell;

internal sealed class SxlValueConverter
{
    private const long MaxSafeInteger = 9007199254740991;
    private int _remaining = 100000;
    private int _remainingBytes = 16777216;
    private static readonly UTF8Encoding StrictUtf8 = new(false,true);
    private void Charge(string text)
    {
        if (text.Length > 1048576) throw new SxlResourceLimitException("MaxStringLength");
        var bytes = StrictUtf8.GetByteCount(text);
        if (bytes > _remainingBytes) throw new SxlResourceLimitException("MaxInputBytes");
        _remainingBytes -= bytes;
    }
    private SxlValue Text(string text) { Charge(text); return SxlValue.String(text); }
    private readonly HashSet<object> _active = new(ReferenceEqualityComparer.Instance);

    public SxlValue ToNode(object? value) => ConvertValue(value, 0);

    private SxlValue ConvertValue(object? value, int depth)
    {
        if (depth > 128) throw new ArgumentException("SXL depth limit exceeded.");
        if (--_remaining < 0) throw new ArgumentException("SXL object node limit exceeded.");
        var originalWrapper = value as PSObject;
        if (originalWrapper is not null) value = originalWrapper.BaseObject;
        if (value is null) return SxlValue.Null;
        if (value is SxlNativeScalar native) { var node = SxlValue.Native(native); Charge(SxlCodec.Canonicalize(node, SxlCodec.NativeCanonicalProfile)); return node; }
        if (value is string s) return Text(s);
        if (value is bool b) return SxlValue.Boolean(b);
        if (value is char c) return Text(c.ToString());
        if (value is Guid guid) return Text(guid.ToString("D"));
        if (value is DateTime date) return Text(date.ToString("O", CultureInfo.InvariantCulture));
        if (value is DateTimeOffset offset) return Text(offset.ToString("O", CultureInfo.InvariantCulture));
        if (value is TimeSpan span) return Text(span.ToString("c", CultureInfo.InvariantCulture));
        if (value is Enum enumeration) return Text(enumeration.ToString());
        if (value is double d) return SxlValue.Number(Finite(d));
        if (value is float f) return SxlValue.Number(Finite(f));
        if (value is decimal m)
        {
            var number = Finite((double)m);
            if (decimal.Parse(number.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) != m)
                throw new ArgumentException("Decimal loses precision in SXL binary64; explicitly convert to string or double.");
            return SxlValue.Number(number);
        }
        if (value is BigInteger big)
        {
            if (BigInteger.Abs(big) > MaxSafeInteger) throw new ArgumentException("Integer exceeds safe binary64 range.");
            return SxlValue.Number((double)big);
        }
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong)
        {
            var bigInt = BigInteger.Parse(System.Convert.ToString(value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
            if (BigInteger.Abs(bigInt) > MaxSafeInteger) throw new ArgumentException("Integer exceeds safe binary64 range.");
            return SxlValue.Number((double)bigInt);
        }
        if (value is IDictionary dictionary)
            return Guard(value, () =>
            {
                var obj = new Dictionary<string,SxlValue>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (entry.Key is not string key) throw new ArgumentException("Object keys must be strings.");
                    if (obj.Count >= 10000) throw new SxlResourceLimitException("MaxObjectMembers");
                    Charge(key);
                    if (obj.ContainsKey(key)) throw new ArgumentException("Duplicate key.");
                    obj.Add(key, ConvertValue(entry.Value, depth + 1));
                }
                return SxlValue.Object(obj);
            });
        if (value is PSCustomObject)
            return Guard(value, () =>
            {
                var obj = new Dictionary<string,SxlValue>(StringComparer.Ordinal);
                foreach (var p in (originalWrapper ?? PSObject.AsPSObject(value)).Properties)
                {
                    if (p is not PSNoteProperty) throw new ArgumentException("Only PSCustomObject note properties are supported.");
                    if (obj.Count >= 10000) throw new SxlResourceLimitException("MaxObjectMembers");
                    Charge(p.Name);
                    obj.Add(p.Name, ConvertValue(p.Value, depth + 1));
                }
                return SxlValue.Object(obj);
            });
        if (value is IEnumerable enumerable)
            return Guard(value, () =>
            {
                var array = new List<SxlValue>();
                foreach (var item in enumerable)
                {
                    if (array.Count >= 100000) throw new SxlResourceLimitException("MaxArrayElements");
                    array.Add(ConvertValue(item, depth + 1));
                }
                return SxlValue.Array(array);
            });
        throw new ArgumentException($"Unsupported type: {value.GetType().FullName}. Use Select-Object or convert to a supported type.");
    }

    private SxlValue Guard(object value, Func<SxlValue> action)
    {
        if (!_active.Add(value)) throw new ArgumentException("Circular reference detected.");
        try { return action(); }
        finally { _active.Remove(value); }
    }

    private static double Finite(double number) => double.IsFinite(number) ? number : throw new ArgumentException("Nonfinite numbers are unsupported.");

    public static object? FromNode(SxlValue node, bool asHashtable, int depth = 0)
    {
        if (depth > 128) throw new ArgumentException("SXL depth limit exceeded.");
        switch (node.Kind)
        {
            case SxlValueKind.Null: return null;
            case SxlValueKind.String: return node.AsString();
            case SxlValueKind.Boolean: return node.AsBoolean();
            case SxlValueKind.Number: return node.AsNumber();
            case SxlValueKind.Array: return node.AsArray().Select(x => FromNode(x, asHashtable, depth + 1)).ToArray();
            case SxlValueKind.Date:
            case SxlValueKind.Timestamp:
            case SxlValueKind.Integer:
            case SxlValueKind.Decimal: return node.AsNative();
        }
        if (node.Kind == SxlValueKind.Object)
        {
            var obj = node.AsObject();
            if (asHashtable)
            {
                var result = new Hashtable(StringComparer.Ordinal);
                foreach (var pair in obj) result.Add(pair.Key, FromNode(pair.Value, true, depth + 1));
                return result;
            }
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var resultObject = new PSObject();
            foreach (var pair in obj)
            {
                if (!names.Add(pair.Key)) throw new ArgumentException("Case-distinct keys require -AsHashtable.");
                resultObject.Properties.Add(new PSNoteProperty(pair.Key, FromNode(pair.Value, false, depth + 1)));
            }
            return resultObject;
        }
        throw new ArgumentException("Unsupported node.");
    }
}
