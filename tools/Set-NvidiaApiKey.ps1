# Stores only Nvidia:ApiKey in the Mobile API project's .NET User Secrets, outside the repository.
# The key is read without echo and passed through stdin, not command-line arguments.
$ErrorActionPreference = 'Stop'
$apiProject = Join-Path $PSScriptRoot '../backend/RentalManagement.MobileApi/RentalManagement.MobileApi.csproj'
$nvidiaSecret = Read-Host 'Paste NVIDIA API key (hidden)' -AsSecureString
$nvidiaPointer = [IntPtr]::Zero
try {
    $nvidiaPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($nvidiaSecret)
    $nvidiaPlainText = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($nvidiaPointer).Trim()
    if ([string]::IsNullOrWhiteSpace($nvidiaPlainText)) { throw 'The key is empty. Nothing was saved.' }
    @{ 'Nvidia:ApiKey' = $nvidiaPlainText } | ConvertTo-Json -Compress | dotnet user-secrets set --project $apiProject
    if ($LASTEXITCODE -ne 0) { throw 'Could not save the key in .NET User Secrets.' }
    Write-Host 'NVIDIA key saved locally. Restart the API. Do not share secrets.json.'
}
finally {
    if ($nvidiaPointer -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($nvidiaPointer) }
    $nvidiaPlainText = $null
    if ($nvidiaSecret) { $nvidiaSecret.Dispose() }
}
