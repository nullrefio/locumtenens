$url = "http://localhost:6244/api/swagger/v1/swagger.json"
$client = New-Object System.Net.WebClient
$json = $client.DownloadString($url)
[System.IO.File]::WriteAllText("C:\code\locumtenens\src\Nullref.LocumTenens.Website\openapi.json", $json, [System.Text.Encoding]::UTF8)
Write-Host "Done - $($json.Length) chars written to both files"
