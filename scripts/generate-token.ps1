param(
    [string]$Role = "User",
    [int]$ExpireMinutes = 60
)

$Secret = $env:JWT_SIGNING_KEY
if ([string]::IsNullOrWhiteSpace($Secret) -or $Secret.Length -lt 32) {
    Write-Error "Set `$env:JWT_SIGNING_KEY first (minimum 32 characters)."
    exit 1
}

$Issuer = if ($env:JWT_ISSUER) { $env:JWT_ISSUER } else { "SCM-4194-AuthServer" }
$Audience = if ($env:JWT_AUDIENCE) { $env:JWT_AUDIENCE } else { "SCM-4194-TrainingApi" }
$Now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$Exp = $Now + ($ExpireMinutes * 60)

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$HeaderJson = '{"alg":"HS256","typ":"JWT"}'
$PayloadObj = @{
    sub = "student-2024193-$($Role.ToLower())"
    role = $Role
    "http://schemas.microsoft.com/ws/2008/06/identity/claims/role" = $Role
    iss = $Issuer
    aud = $Audience
    iat = $Now
    exp = $Exp
}
$PayloadJson = ($PayloadObj | ConvertTo-Json -Compress)

$SigningInput = "$(ConvertTo-Base64Url([Text.Encoding]::UTF8.GetBytes($HeaderJson))).$(ConvertTo-Base64Url([Text.Encoding]::UTF8.GetBytes($PayloadJson)))"
$Hmac = New-Object System.Security.Cryptography.HMACSHA256
$Hmac.Key = [Text.Encoding]::UTF8.GetBytes($Secret)
$Sig = ConvertTo-Base64Url($Hmac.ComputeHash([Text.Encoding]::ASCII.GetBytes($SigningInput)))

Write-Output "$SigningInput.$Sig"
