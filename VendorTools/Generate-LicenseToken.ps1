param(
    [Parameter(Mandatory = $true)]
    [string]$CustomerName,

    [Parameter(Mandatory = $true)]
    [string]$StoreUrl,

    [Parameter(Mandatory = $true)]
    [string]$InstallationGuid,

    [int]$DurationDays = 365,
    [string]$PlanName = "AI Chatbot Subscription"
)

$privateKeyXml = @'
<RSAKeyValue><Modulus>stD+TpH4kTIsrcDkKzbtnef+nOHizki0Klm1odasBOGvVimbeYNMFUAHPb2GHdg7Dz01uF2kUI0kn80LCAn6e4t7X1REeFktAKNrzp/2nDDlF8/DGz/LyupNT6NGvi4IwXqbirk+136v9nWIQMJmOcuN8IBDbZ7Hz3K4+ZEdxHEWUDk8uLrKal9vvfwgK3MSK3T4S7mhlvOAcONz7BuiFWFBSLQXOxZhOpXRPz/3qlOWVW8dKQ0qPWVoSXjq0LnLb3e8klrTOmVFNKSmrhDrWsfWlLLH9pP6b9XctoO5AKExHs0bE0hsJ98GTkiAIz3u7I2dtnHse28IZCQXoo7LBQ==</Modulus><Exponent>AQAB</Exponent><P>z7qxM0m2tCugt86C34Uvghw/2nNT7Y8mpJMeju99LquEqLc9FE4TqAWS4/KXLs/RH+PeQpDjpOF5GJPMRod4pnvcqFJo7P9Zg44kfcpFspra+esLQbDBA0IEco3qoneDLUt4JfWRQtHe0VoCUoOsZA/GvodQiRD5bFTA7P2XQIs=</P><Q>3F5YFUM+MDuPw3JzKAOY06T/5XuP1GvcAxPWoPeLNt9U5KxogNPz4Z0VLL/NoKZj4WLtWWIjDgkzRNir8eUJn2u6a4fe6Wuw9r0NmYsewdsjIhQcsGFAYcChzhZE/nAtwDOUd4/5VprC+vKbBBuZARliBhRz7gtZysr4PKrmhK8=</Q><DP>fZjqlREHt839IcVqGc2EWQ3Nib5bS3JXMgCF5HRm4vXvgrcv5fwDJH8iPlKqGDKsxbRX6TWDfmiZeEO8qhQ03axcUSVqrYkCzWj/JVNMat34ck0sBC7jtJ2Q5NZrvIm4NYXBAmqExrrwFvJuHwfgDqv/Ram5BvbNaDOiZmg5sFs=</DP><DQ>sz6+ENV4MQ1Re52NU3/RgF1WlBe0PwlYlNw/GQEhKInx6GrgOeGtHteBkLuWi1SsK3knLCwp7VHIdPh0q7Yr5JNgt/R1eZHSCHBwLnM9mlsfsamASGtiTeC8+/+bMQaYAB00ZyghnLMXY72QH4A/LOizldRvE7IB4HTGA7rS9Bs=</DQ><InverseQ>G0OsW6Qosxun/9DuCpfI+TPIHPT3pRrsT9ScVi60SS/AR7JmajQXjrTXeOX3IM6l854ntx0gSrQwrsWYTQcCxfF1IWctMQg2iG2XD2AjgmUcsf58F8GRgHsjPqkGjqE8NmhCx77yAgO8DcE1s0ZesusTlz7NmlrfUtx1N5m+e9o=</InverseQ><D>WoJWdkaEXlnbK4d69jSzST3oLlhXiLpcFyOZP/V81Gu3aBFfVL4UgJ0MDUAk5m5QVoJQ8qTTSsJmS0xpzQPf+TC8nZ/1mETq9mvBYbCuDpjhHJBY3S4JZQf7YdfvMsvyOpxopmrlWAYT4tfSw5SiUZaqnZUOjCnWUTZsUkYVnxwV0yE+ofllVy8pKS8wwQVSoR+XC8ZljHT4Bh3H6Bm4hxXxBHu3dh+BGLGKyMEVNGxWXjZ8bHARbZmj2gFESl2gBQq9244g0IPQOSF3VRbWhy9kddT0NuHLKJz0joJqQBU85Vt1MY1nYMa42addOCNQ98nP6iTqR924qrzE/9Il8Q==</D></RSAKeyValue>
'@

function ConvertTo-Base64Url([byte[]]$bytes) {
    return [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$payload = [ordered]@{
    licenseId = [Guid]::NewGuid().ToString("N")
    customerName = $CustomerName
    storeUrl = $StoreUrl
    installationGuid = $InstallationGuid
    planName = $PlanName
    expiresOnUtc = [DateTime]::UtcNow.AddDays($DurationDays).ToString("o")
}

$payloadJson = ($payload | ConvertTo-Json -Compress)
$payloadBytes = [System.Text.Encoding]::UTF8.GetBytes($payloadJson)

$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider 2048
$rsa.FromXmlString($privateKeyXml)
$signatureBytes = $rsa.SignData($payloadBytes, [System.Security.Cryptography.SHA256CryptoServiceProvider]::new())

$token = "$(ConvertTo-Base64Url $payloadBytes).$(ConvertTo-Base64Url $signatureBytes)"

Write-Output ""
Write-Output "License token:"
Write-Output $token
Write-Output ""
Write-Output "Expires on: $($payload.expiresOnUtc)"
