@{
    RootModule = 'SXL.PowerShell.dll'
    ModuleVersion = '0.3.0'
    GUID = '6176b03c-e469-47a9-bd36-21e9657c7741'
    Author = 'SXL contributors'
    CompanyName = 'sxl-lang'
    Copyright = 'Licensed under Apache-2.0'
    Description = 'SXL core 0.3 PowerShell cmdlets, backed by Sxl.Core.'
    PowerShellVersion = '7.4'
    CompatiblePSEditions = @('Core')
    RequiredAssemblies = @('Sxl.Core.dll')
    CmdletsToExport = @('ConvertTo-Sxl','ConvertFrom-Sxl','Test-Sxl','Format-Sxl','Import-Sxl','Export-Sxl')
    FunctionsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
    PrivateData = @{
        PSData = @{
            ReleaseNotes = 'Bundles Sxl.Core 0.3.0; native values, explicit canonical profiles and bounded conversion.'
            Tags = @('SXL','Serialization','LLM')
            LicenseUri = 'https://github.com/sxl-lang/sxl-powershell/blob/main/LICENSE'
            ProjectUri = 'https://github.com/sxl-lang/sxl-powershell'
        }
    }
}
