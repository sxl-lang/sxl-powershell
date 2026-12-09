using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Management.Automation;
using System.Text.Json.Nodes;
using Sxl;

namespace Sxl.PowerShell;

internal sealed class SxlValueConverter
{
    private const long MaxSafeInteger = 9007199254740991;
    private int _remaining = 100000;
    private readonly HashSet<object> _active = new(ReferenceEqualityComparer.Instance);

    public JsonNode? ToNode(object? value) => ConvertValue(value, 0);

    private JsonNode? ConvertValue(object? value, int depth)
    {
        if (depth > SxlCodec.MaxDepth) throw new ArgumentException("SXL depth limit exceeded.");
        if (--_remaining < 0) throw new ArgumentException("SXL object node limit exceeded.");
        var originalWrapper = value as PSObject;
        if (originalWrapper is not null) value = originalWrapper.BaseObject;
        if (value is null) return null;
        if (value is string s) return JsonValue.Create(s);
        if (value is bool b) return JsonValue.Create(b);
        if (value is char c) return JsonValue.Create(c.ToString());
        if (value is Guid guid) return JsonValue.Create(guid.ToString("D"));
        if (value is DateTime date) return JsonValue.Create(date.ToString("O", CultureInfo.InvariantCulture));
        if (value is DateTimeOffset offset) return JsonValue.Create(offset.ToString("O", CultureInfo.InvariantCulture));
        if (value is TimeSpan span) return JsonValue.Create(span.ToString("c", CultureInfo.InvariantCulture));
        if (value is Enum enumeration) return JsonValue.Create(enumeration.ToString());
        if (value is double d) return JsonValue.Create(Finite(d));
        if (value is float f) return JsonValue.Create(Finite(f));
        if (value is decimal m)
        {
            var number = Finite((double)m);
            if (decimal.Parse(number.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) != m)
                throw new ArgumentException("Decimal loses precision in SXL binary64; explicitly convert to string or double.");
            return JsonValue.Create(number);
        }
        if (value is BigInteger big)
        {
            if (BigInteger.Abs(big) > MaxSafeInteger) throw new ArgumentException("Integer exceeds safe binary64 range.");
            return JsonValue.Create((double)big);
        }
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong)
        {
            var bigInt = BigInteger.Parse(System.Convert.ToString(value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
            if (BigInteger.Abs(bigInt) > MaxSafeInteger) throw new ArgumentException("Integer exceeds safe binary64 range.");
            return JsonValue.Create((double)bigInt);
        }
        if (value is IDictionary dictionary)
            return Guard(value, () =>
            {
                var obj = new JsonObject();
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (entry.Key is not string key) throw new ArgumentException("Object keys must be strings.");
                    if (obj.ContainsKey(key)) throw new ArgumentException("Duplicate key.");
                    obj.Add(key, ConvertValue(entry.Value, depth + 1));
                }
                return obj;
            });
        if (value is PSCustomObject)
            return Guard(value, () =>
            {
                var obj = new JsonObject();
                foreach (var p in (originalWrapper ?? PSObject.AsPSObject(value)).Properties)
                {
                    if (p is not PSNoteProperty) throw new ArgumentException("Only PSCustomObject note properties are supported.");
                    obj.Add(p.Name, ConvertValue(p.Value, depth + 1));
                }
                return obj;
            });
        if (value is IEnumerable enumerable)
            return Guard(value, () =>
            {
                var array = new JsonArray();
                foreach (var item in enumerable) array.Add(ConvertValue(item, depth + 1));
                return array;
            });
        throw new ArgumentException($"Unsupported type: {value.GetType().FullName}. Use Select-Object or convert to a supported type.");
    }

    private JsonNode Guard(object value, Func<JsonNode> action)
    {
        if (!_active.Add(value)) throw new ArgumentException("Circular reference detected.");
        try { return action(); }
        finally { _active.Remove(value); }
    }

    private static double Finite(double number) => double.IsFinite(number) ? number : throw new ArgumentException("Nonfinite numbers are unsupported.");

    public static object? FromNode(JsonNode? node, bool asHashtable, int depth = 0)
    {
        if (depth > SxlCodec.MaxDepth) throw new ArgumentException("SXL depth limit exceeded.");
        if (node is null) return null;
        if (node is JsonValue v)
        {
            if (v.TryGetValue<string>(out var s)) return s;
            if (v.TryGetValue<bool>(out var b)) return b;
            if (v.TryGetValue<double>(out var d)) return d;
            throw new ArgumentException("Unsupported scalar.");
        }
        if (node is JsonArray array) return array.Select(x => FromNode(x, asHashtable, depth + 1)).ToArray();
        if (node is JsonObject obj)
        {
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
