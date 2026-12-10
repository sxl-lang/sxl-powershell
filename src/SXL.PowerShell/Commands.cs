using System.IO;
using System.Management.Automation;
using System.Text;
using Sxl;

namespace Sxl.PowerShell;

internal static class AdapterLimits
{
    internal const int MaxInputBytes = 16777216;
    internal const int MaxPipelineRecords = 99999;
    internal static string ReadFile(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxInputBytes) throw new SxlResourceLimitException("MaxInputBytes");
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = stream.Read(chunk, 0, chunk.Length)) != 0)
        {
            if (count > MaxInputBytes - buffer.Length) throw new SxlResourceLimitException("MaxInputBytes");
            buffer.Write(chunk, 0, count);
        }
        var bytes = buffer.ToArray();
        int offset = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf ? 3 : 0;
        return new UTF8Encoding(false,true).GetString(bytes, offset, bytes.Length - offset);
    }
}

[Cmdlet(VerbsData.ConvertTo,"Sxl")]
[OutputType(typeof(string))]
public sealed class ConvertToSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,ValueFromPipeline=true,Position=0)][AllowNull]
    public object? InputObject {get;set;}
    [Parameter] public SwitchParameter AsArray {get;set;}
    [Parameter] public SwitchParameter NoTables {get;set;}
    [Parameter] public SwitchParameter Canonical {get;set;}
    [Parameter][ValidateSet(SxlCodec.HistoricalCanonicalProfile,SxlCodec.NativeCanonicalProfile,IgnoreCase=false)]
    public string? CanonicalProfile {get;set;}
    private readonly List<SxlValue> _values = new();
    private readonly SxlValueConverter _converter = new();
    protected override void ProcessRecord()
    {
        if (_values.Count >= AdapterLimits.MaxPipelineRecords)
            ThrowTerminatingError(new ErrorRecord(new SxlResourceLimitException("MaxPipelineRecords"),"SxlPipelineLimit",ErrorCategory.LimitsExceeded,null));
        try { _values.Add(_converter.ToNode(InputObject)); }
        catch (Exception e) { ThrowTerminatingError(new ErrorRecord(e,"SxlSerializationError",ErrorCategory.InvalidData,null)); }
    }
    protected override void EndProcessing()
    {
        if (_values.Count == 0) return;
        try
        {
            var node = _values.Count == 1 && !AsArray ? _values[0] : SxlValue.Array(_values);
            WriteObject((Canonical || CanonicalProfile is not null) ? SxlCodec.Canonicalize(node, CanonicalProfile ?? SxlCodec.HistoricalCanonicalProfile) : SxlCodec.Stringify(node, new SxlWriteOptions(Tables: !NoTables)));
        }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlSerializationError",ErrorCategory.InvalidData,null)); }
    }
}

[Cmdlet(VerbsData.ConvertFrom,"Sxl")]
public sealed class ConvertFromSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,ValueFromPipeline=true,Position=0)][AllowEmptyString]
    public string InputObject {get;set;} = "";
    [Parameter] public SwitchParameter AsHashtable {get;set;}
    [Parameter] public SwitchParameter NoEnumerate {get;set;}
    protected override void ProcessRecord()
    {
        try { WriteObject(SxlValueConverter.FromNode(SxlCodec.Parse(InputObject),AsHashtable), !NoEnumerate); }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlDeserializationError",ErrorCategory.InvalidData,null)); }
    }
}

[Cmdlet(VerbsDiagnostic.Test,"Sxl")]
[OutputType(typeof(bool))]
public sealed class TestSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,ValueFromPipeline=true,Position=0)][AllowEmptyString]
    public string InputObject {get;set;} = "";
    protected override void ProcessRecord()
    {
        try { SxlCodec.Parse(InputObject); WriteObject(true); }
        catch (SxlParseException) { WriteObject(false); }
        catch (SxlResourceLimitException) { WriteObject(false); }
        catch (SxlExactNumberLimitException) { WriteObject(false); }
    }
}

[Cmdlet("Format","Sxl")]
[OutputType(typeof(string))]
public sealed class FormatSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,ValueFromPipeline=true,Position=0)][AllowEmptyString]
    public string InputObject {get;set;} = "";
    [Parameter] public SwitchParameter NoTables {get;set;}
    [Parameter] public SwitchParameter Canonical {get;set;}
    [Parameter][ValidateSet(SxlCodec.HistoricalCanonicalProfile,SxlCodec.NativeCanonicalProfile,IgnoreCase=false)]
    public string? CanonicalProfile {get;set;}
    protected override void ProcessRecord()
    {
        try { WriteObject((Canonical || CanonicalProfile is not null) ? SxlCodec.Canonicalize(SxlCodec.Parse(InputObject), CanonicalProfile ?? SxlCodec.HistoricalCanonicalProfile) : SxlCodec.Stringify(SxlCodec.Parse(InputObject), new SxlWriteOptions(Tables: !NoTables))); }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlFormatError",ErrorCategory.InvalidData,null)); }
    }
}

[Cmdlet(VerbsData.Import,"Sxl")]
public sealed class ImportSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,Position=0)][ValidateNotNullOrEmpty]
    public string Path {get;set;} = "";
    [Parameter] public SwitchParameter AsHashtable {get;set;}
    [Parameter] public SwitchParameter NoEnumerate {get;set;}
    protected override void ProcessRecord()
    {
        try
        {
            var file = SessionState.Path.GetUnresolvedProviderPathFromPSPath(Path);
            var data = AdapterLimits.ReadFile(file);
            WriteObject(SxlValueConverter.FromNode(SxlCodec.Parse(data),AsHashtable), !NoEnumerate);
        }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlImportError",ErrorCategory.ReadError,Path)); }
    }
}

[Cmdlet(VerbsData.Export,"Sxl",SupportsShouldProcess=true,ConfirmImpact=ConfirmImpact.Medium)]
public sealed class ExportSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,Position=0)][ValidateNotNullOrEmpty]
    public string Path {get;set;} = "";
    [Parameter(Mandatory=true,ValueFromPipeline=true)][AllowNull]
    public object? InputObject {get;set;}
    [Parameter] public SwitchParameter Force {get;set;}
    [Parameter] public SwitchParameter AsArray {get;set;}
    [Parameter] public SwitchParameter NoTables {get;set;}
    [Parameter] public SwitchParameter Canonical {get;set;}
    [Parameter][ValidateSet(SxlCodec.HistoricalCanonicalProfile,SxlCodec.NativeCanonicalProfile,IgnoreCase=false)]
    public string? CanonicalProfile {get;set;}
    private readonly List<SxlValue> _values = new();
    private readonly SxlValueConverter _converter = new();
    protected override void ProcessRecord()
    {
        if (_values.Count >= AdapterLimits.MaxPipelineRecords)
            ThrowTerminatingError(new ErrorRecord(new SxlResourceLimitException("MaxPipelineRecords"),"SxlPipelineLimit",ErrorCategory.LimitsExceeded,null));
        try { _values.Add(_converter.ToNode(InputObject)); }
        catch (Exception e) { ThrowTerminatingError(new ErrorRecord(e,"SxlSerializationError",ErrorCategory.InvalidData,null)); }
    }
    protected override void EndProcessing()
    {
        if (_values.Count == 0) return;
        try
        {
            var file = SessionState.Path.GetUnresolvedProviderPathFromPSPath(Path);
            if (File.Exists(file) && !Force) throw new IOException("File exists. Use -Force to overwrite.");
            var node = _values.Count == 1 && !AsArray ? _values[0] : SxlValue.Array(_values);
            var text = (Canonical || CanonicalProfile is not null) ? SxlCodec.Canonicalize(node, CanonicalProfile ?? SxlCodec.HistoricalCanonicalProfile) : SxlCodec.Stringify(node,new SxlWriteOptions(Tables: !NoTables));
            if (ShouldProcess(file,"Write SXL file"))
            {
                using var stream = new FileStream(file, Force ? FileMode.Create : FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var writer = new StreamWriter(stream,new UTF8Encoding(false,true));
                writer.Write(text);
            }
        }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlExportError",ErrorCategory.WriteError,Path)); }
    }
}
