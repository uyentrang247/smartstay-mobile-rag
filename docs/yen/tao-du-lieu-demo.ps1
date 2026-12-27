# Tạo dữ liệu demo qua API thật, chạy lại nhiều lần cũng không tạo trùng.
# Cách dùng: bật backend (môi trường Development) rồi chạy:
#   powershell -ExecutionPolicy Bypass -File docs\yen\tao-du-lieu-demo.ps1
# 3 chủ trọ và 3 khách đang ở đã có sẵn từ backend. Script thêm:
#   - 1 khách vừa kết thúc hợp đồng (0910000004)
#   - 2 phiếu báo hỏng của khách 1: 1 phiếu Mới gửi kèm 3 ảnh, 1 phiếu Hoàn tất
#   - 1 hóa đơn chưa thu của khách 2, để demo cảnh báo nợ khi kết thúc hợp đồng
param([string]$BaseUrl = 'http://127.0.0.1:5000')

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http, System.Drawing
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$DemoPassword = '123456' # mật khẩu mẫu của AppDbSeeder, chỉ dùng khi chạy Development
$EndedPhone = '0910000004'
$client = New-Object System.Net.Http.HttpClient

function Invoke-Api([string]$Method, [string]$Path, [string]$Token, $Content) {
    $request = New-Object System.Net.Http.HttpRequestMessage((New-Object System.Net.Http.HttpMethod($Method)), "$BaseUrl$Path")
    if ($Token) { $request.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $Token) }
    if ($Content -is [System.Net.Http.HttpContent]) { $request.Content = $Content }
    elseif ($null -ne $Content) {
        $json = $Content | ConvertTo-Json -Compress
        $request.Content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, 'application/json')
    }
    $response = $client.SendAsync($request).Result
    $body = $response.Content.ReadAsStringAsync().Result | ConvertFrom-Json
    [pscustomobject]@{ Ok = $response.IsSuccessStatusCode; Status = [int]$response.StatusCode; Data = $body.data; Message = $body.message }
}

function Assert-Ok($Result, [string]$Step) {
    if (-not $Result.Ok) { throw "$Step thất bại ($($Result.Status)): $($Result.Message)" }
    $Result.Data
}

function Get-Token([string]$Phone, [string]$Password = $DemoPassword) {
    $result = Invoke-Api POST '/api/auth/login' $null @{ identifier = $Phone; password = $Password }
    if ($result.Ok) { $result.Data.token }
}

# Ảnh minh họa tự vẽ, ghi rõ là ảnh mẫu để không ai nhầm với giấy tờ thật.
function New-SampleImage([string]$Text, [string]$Color) {
    $bitmap = New-Object System.Drawing.Bitmap(800, 500)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.Clear([System.Drawing.ColorTranslator]::FromHtml($Color))
    $graphics.TextRenderingHint = 'AntiAlias'
    $font = New-Object System.Drawing.Font('Segoe UI', 34, [System.Drawing.FontStyle]::Bold)
    $format = New-Object System.Drawing.StringFormat
    $format.Alignment = 'Center'; $format.LineAlignment = 'Center'
    $graphics.DrawString($Text, $font, [System.Drawing.Brushes]::White, (New-Object System.Drawing.RectangleF(20, 20, 760, 460)), $format)
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $graphics.Dispose(); $bitmap.Dispose()
    , $stream.ToArray()
}

function New-Form([hashtable]$Fields, [object[]]$Images) {
    $form = New-Object System.Net.Http.MultipartFormDataContent
    foreach ($key in $Fields.Keys) { $form.Add((New-Object System.Net.Http.StringContent([string]$Fields[$key])), $key) }
    foreach ($image in $Images) { $form.Add((New-Object System.Net.Http.ByteArrayContent(, [byte[]]$image.Bytes)), $image.Name, 'anh-mau.jpg') }
    , $form
}

$landlord1 = Get-Token '0900000001'
$landlord2 = Get-Token '0900000002'
$tenant1 = Get-Token '0910000001'
if (-not ($landlord1 -and $landlord2 -and $tenant1)) {
    throw 'Không đăng nhập được tài khoản mẫu. Hãy kiểm tra backend đã chạy ở môi trường Development chưa.'
}

# ---------- Khách vừa kết thúc hợp đồng ----------
if (Get-Token $EndedPhone) {
    Write-Host 'Khách đã hết hợp đồng: có sẵn, bỏ qua.'
}
else {
    $room = @(Assert-Ok (Invoke-Api GET '/api/contracts/available-rooms' $landlord1) 'Lấy phòng trống')[0]
    if (-not $room) { throw 'Chủ trọ 1 không còn phòng trống để tạo khách mẫu.' }
    $form = New-Form @{
        roomId = $room.id; fullName = 'Lê Minh Cũ'; phone = $EndedPhone; email = 'khach4@example.invalid'
        citizenId = '079200000004'; startDate = (Get-Date).AddMonths(-6).ToString('yyyy-MM-dd'); durationMonths = 6
        rent = [int]$room.rent; deposit = [int]$room.deposit; initialElectricity = 100; initialWater = 10
    } @(
        @{ Name = 'citizenFront'; Bytes = (New-SampleImage "ẢNH MẪU`nCCCD mặt trước" '#3A6EA5') },
        @{ Name = 'citizenBack'; Bytes = (New-SampleImage "ẢNH MẪU`nCCCD mặt sau" '#5B7F95') })
    $contract = Assert-Ok (Invoke-Api POST '/api/contracts' $landlord1 $form) 'Tạo hợp đồng'
    if (-not $contract.temporaryPassword) { throw 'SMTP đang bật nên API không trả mật khẩu tạm. Hãy tắt cấu hình Smtp rồi tạo lại database demo.' }

    $token = Get-Token $EndedPhone $contract.temporaryPassword
    Assert-Ok (Invoke-Api POST '/api/auth/change-password' $token @{ currentPassword = $contract.temporaryPassword; newPassword = $DemoPassword }) 'Đổi mật khẩu' | Out-Null
    Assert-Ok (Invoke-Api POST "/api/contracts/$($contract.contractId)/end" $landlord1 @{ confirmUnpaid = $false }) 'Kết thúc hợp đồng' | Out-Null
    Write-Host "Đã tạo khách hết hợp đồng (phòng $($room.code) đã trống lại)."
}

# ---------- Phiếu báo hỏng ----------
if (@(Assert-Ok (Invoke-Api GET '/api/maintenance-tickets' $tenant1) 'Xem phiếu').Count -gt 0) {
    Write-Host 'Phiếu báo hỏng: có sẵn, bỏ qua.'
}
else {
    $done = Assert-Ok (Invoke-Api POST '/api/maintenance-tickets' $tenant1 (New-Form @{ category = 'WATER'; description = 'Vòi nước bồn rửa bị rò, nhỏ giọt cả đêm.' } @())) 'Gửi phiếu 1'
    Assert-Ok (Invoke-Api POST "/api/maintenance-tickets/$($done.id)/accept" $landlord1) 'Tiếp nhận' | Out-Null
    Assert-Ok (Invoke-Api POST "/api/maintenance-tickets/$($done.id)/complete" $landlord1 @{ note = 'Đã thay gioăng vòi nước.' }) 'Hoàn tất' | Out-Null
    $photos = 1..3 | ForEach-Object { @{ Name = 'images'; Bytes = (New-SampleImage "ẢNH MẪU`nBóng đèn hỏng $_" '#8A6D3B') } }
    Assert-Ok (Invoke-Api POST '/api/maintenance-tickets' $tenant1 (New-Form @{ category = 'ELECTRIC'; description = 'Bóng đèn phòng tắm bị cháy, bật không sáng.' } $photos)) 'Gửi phiếu 2' | Out-Null
    Write-Host 'Đã tạo 2 phiếu báo hỏng.'
}

# ---------- Hóa đơn chưa thu ----------
$contract2 = @(Assert-Ok (Invoke-Api GET '/api/contracts?status=ACTIVE' $landlord2) 'Xem hợp đồng')[0]
$now = Get-Date
$reading = Invoke-Api POST '/api/meter-readings' $landlord2 @{
    contractId = $contract2.id; year = $now.Year; month = $now.Month; newElectricity = 85; newWater = 6
}
if ($reading.Ok) {
    $invoice = Invoke-Api POST '/api/invoices' $landlord2 @{ contractId = $contract2.id; year = $now.Year; month = $now.Month }
    if ($invoice.Ok) { Write-Host 'Đã tạo 1 hóa đơn chưa thu cho khách 2.' } else { Write-Host "Hóa đơn: $($invoice.Message)" }
}
else { Write-Host "Chỉ số điện nước: $($reading.Message)" }

Write-Host "`nTài khoản demo (mật khẩu mẫu chung nằm trong AppDbSeeder.DemoPassword):"
Write-Host '  Chủ trọ       : 0900000001, 0900000002, 0900000003'
Write-Host '  Khách đang ở  : 0910000001, 0910000002, 0910000003'
Write-Host "  Khách hết HĐ  : $EndedPhone"
