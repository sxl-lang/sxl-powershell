using System.IO;
using System.Management.Automation;
using System.Text;
using Sxl;

namespace Sxl.PowerShell;

[Cmdlet(VerbsData.ConvertTo,"Sxl")]
[OutputType(typeof(string))]
public sealed class ConvertToSxlCommand : PSCmdlet
{
    [Parameter(Mandatory=true,ValueFromPipeline=true,Position=0)][AllowNull]
    public object? InputObject {get;set;}
    [Parameter] public SwitchParameter AsArray {get;set;}
    [Parameter] public SwitchParameter NoTables {get;set;}
    [Parameter] public SwitchParameter Canonical {get;set;}
    private readonly List<object?> _values = new();
    protected override void ProcessRecord() => _values.Add(InputObject);
    protected override void EndProcessing()
    {
        if (_values.Count == 0) return;
        try
        {
            var converter = new SxlValueConverter();
            var node = _values.Count == 1 && !AsArray ? converter.ToNode(_values[0]) : converter.ToNode(_values);
            WriteObject(Canonical ? SxlCodec.Canonicalize(node) : SxlCodec.Stringify(node, new SxlWriteOptions(Tables: !NoTables)));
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
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlDeserializationError",ErrorCategory.InvalidData,InputObject)); }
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
    protected override void ProcessRecord()
    {
        try { WriteObject(Canonical ? SxlCodec.Canonicalize(SxlCodec.Parse(InputObject)) : SxlCodec.Stringify(SxlCodec.Parse(InputObject), new SxlWriteOptions(Tables: !NoTables))); }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlFormatError",ErrorCategory.InvalidData,InputObject)); }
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
            var data = File.ReadAllText(file,new UTF8Encoding(false,true));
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
    private readonly List<object?> _values = new();
    protected override void ProcessRecord() => _values.Add(InputObject);
    protected override void EndProcessing()
    {
        if (_values.Count == 0) return;
        try
        {
            var file = SessionState.Path.GetUnresolvedProviderPathFromPSPath(Path);
            if (File.Exists(file) && !Force) throw new IOException("File exists. Use -Force to overwrite.");
            var converter = new SxlValueConverter();
            var node = _values.Count == 1 && !AsArray ? converter.ToNode(_values[0]) : converter.ToNode(_values);
            var text = Canonical ? SxlCodec.Canonicalize(node) : SxlCodec.Stringify(node,new SxlWriteOptions(Tables: !NoTables));
            if (ShouldProcess(file,"Write SXL file")) File.WriteAllText(file,text,new UTF8Encoding(false,true));
        }
        catch (Exception e) { WriteError(new ErrorRecord(e,"SxlExportError",ErrorCategory.WriteError,Path)); }
    }
}
