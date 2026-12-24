using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using RentalManagement.MobileApi.Models.DTOs;

namespace RentalManagement.MobileApi.Services;

/// <summary>
/// Quản lý tài khoản ngân hàng nhận tiền riêng cho từng Chủ trọ (lưu trên SQLite bảng LandlordBankAccounts)
/// và sinh chuỗi VietQR Napas247 chuẩn EMVCo + CRC-16/CCITT-FALSE.
/// </summary>
public class VietQrService
{
    private static readonly IReadOnlyList<BankOptionDto> Banks =
    [
        new("MB", "970422", "MB Bank"),
        new("VCB", "970436", "Vietcombank"),
        new("BIDV", "970418", "BIDV"),
        new("ICB", "970415", "VietinBank"),
        new("TCB", "970407", "Techcombank"),
        new("ACB", "970416", "ACB"),
        new("VPB", "970432", "VPBank"),
        new("TPB", "970423", "TPBank"),
        new("STB", "970403", "Sacombank"),
        new("AGR", "970405", "Agribank"),
        new("OCB", "970448", "OCB"),
        new("MSB", "970426", "MSB"),
        new("VIB", "970441", "VIB"),
        new("SHB", "970443", "SHB"),
        new("HDB", "970437", "HDBank")
    ];

    private static readonly Dictionary<string, BankOptionDto> BankMap =
        Banks.ToDictionary(b => b.Code, StringComparer.OrdinalIgnoreCase);

    private readonly string _connectionString;

    public VietQrService(IConfiguration configuration)
        : this(configuration.GetConnectionString("DefaultConnection") ?? "Data Source=rental_mobile.db")
    {
    }

    public VietQrService(string connectionString)
    {
        _connectionString = connectionString;
        EnsureSchema();
    }

    public IReadOnlyList<BankOptionDto> GetSupportedBanks() => Banks;

    public LandlordBankAccountDto? GetBankAccount(long landlordId)
    {
        if (landlordId <= 0)
            return null;

        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT LandlordId, BankCode, AccountNumber, AccountName, UpdatedAt
            FROM LandlordBankAccounts
            WHERE LandlordId = $landlordId
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        var bankCode = reader.GetString(1);
        var bank = BankMap.GetValueOrDefault(bankCode);
        return new LandlordBankAccountDto(
            reader.GetInt64(0),
            bank?.Code ?? bankCode,
            bank?.Bin ?? string.Empty,
            bank?.Name ?? bankCode,
            reader.GetString(2),
            reader.GetString(3),
            DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));
    }

    public LandlordBankAccountDto SaveBankAccount(long landlordId, UpdateBankAccountRequest request)
    {
        if (landlordId <= 0)
            throw new ArgumentException("LandlordId không hợp lệ.");

        var code = (request.BankCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!BankMap.TryGetValue(code, out var bank))
            throw new ArgumentException("Mã ngân hàng không được hỗ trợ.");

        var accountNumber = (request.AccountNumber ?? string.Empty).Trim();
        if (accountNumber.Length is < 6 or > 25 || !accountNumber.All(char.IsLetterOrDigit))
            throw new ArgumentException("Số tài khoản phải từ 6 đến 25 ký tự (chỉ gồm chữ và số).");

        var accountName = NormalizeAccountName(request.AccountName);
        if (accountName.Length is < 2 or > 100)
            throw new ArgumentException("Tên chủ tài khoản phải từ 2 đến 100 ký tự.");

        var now = DateTime.UtcNow;
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO LandlordBankAccounts (LandlordId, BankCode, AccountNumber, AccountName, UpdatedAt)
            VALUES ($landlordId, $bankCode, $accountNumber, $accountName, $updatedAt)
            ON CONFLICT(LandlordId) DO UPDATE SET
                BankCode = excluded.BankCode,
                AccountNumber = excluded.AccountNumber,
                AccountName = excluded.AccountName,
                UpdatedAt = excluded.UpdatedAt;
            """;
        cmd.Parameters.AddWithValue("$landlordId", landlordId);
        cmd.Parameters.AddWithValue("$bankCode", bank.Code);
        cmd.Parameters.AddWithValue("$accountNumber", accountNumber);
        cmd.Parameters.AddWithValue("$accountName", accountName);
        cmd.Parameters.AddWithValue("$updatedAt", now.ToString("O", CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();

        return new LandlordBankAccountDto(
            landlordId,
            bank.Code,
            bank.Bin,
            bank.Name,
            accountNumber,
            accountName,
            now);
    }

    public VietQrDto BuildVietQr(LandlordBankAccountDto? account, decimal amount, string transferContent)
    {
        var cleanContent = SanitizeAscii(transferContent, maxLength: 50);
        if (account is null || string.IsNullOrWhiteSpace(account.BankBin) || string.IsNullOrWhiteSpace(account.AccountNumber))
        {
            return new VietQrDto(
                false,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                string.Empty,
                amount,
                cleanContent,
                string.Empty);
        }

        var payload = BuildNapas247Payload(account.BankBin, account.AccountNumber, amount, cleanContent);
        return new VietQrDto(
            true,
            account.BankCode,
            account.BankName,
            account.BankBin,
            account.AccountNumber,
            account.AccountName,
            amount,
            cleanContent,
            payload);
    }

    /// <summary>
    /// Sinh chuỗi payload EMVCo QR chuẩn Napas247 (AID A000000727, service QRIBFTTA, tiền tệ VND 704, CRC16-CCITT).
    /// </summary>
    public static string BuildNapas247Payload(string bankBin, string accountNumber, decimal amount, string transferContent)
    {
        var beneficiary = Tlv("00", bankBin.Trim()) + Tlv("01", accountNumber.Trim());
        var merchantAccount = Tlv("00", "A000000727") + Tlv("01", beneficiary) + Tlv("02", "QRIBFTTA");

        var sb = new StringBuilder();
        sb.Append(Tlv("00", "01"));            // Payload Format Indicator
        sb.Append(Tlv("01", "12"));            // Point of Initiation Method: Dynamic QR
        sb.Append(Tlv("38", merchantAccount)); // Consumer Account Information (NAPAS 247)
        sb.Append(Tlv("53", "704"));           // Currency: VND

        var roundedAmount = Math.Round(amount, 0, MidpointRounding.AwayFromZero);
        if (roundedAmount > 0)
            sb.Append(Tlv("54", roundedAmount.ToString(CultureInfo.InvariantCulture)));

        sb.Append(Tlv("58", "VN"));            // Country Code

        var cleanInfo = SanitizeAscii(transferContent, maxLength: 50);
        if (!string.IsNullOrEmpty(cleanInfo))
            sb.Append(Tlv("62", Tlv("08", cleanInfo)));

        var withoutCrc = sb.ToString() + "6304";
        return withoutCrc + ComputeCrc16CcittFalse(withoutCrc);
    }

    public static string ComputeCrc16CcittFalse(string input)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(input))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }

    private static string Tlv(string tag, string value) =>
        $"{tag}{value.Length:D2}{value}";

    private static string NormalizeAccountName(string? value)
    {
        var stripped = RemoveDiacritics((value ?? string.Empty).Trim());
        var sb = new StringBuilder();
        var prevSpace = false;
        foreach (var ch in stripped)
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(char.ToUpperInvariant(ch));
                prevSpace = false;
            }
            else if (char.IsWhiteSpace(ch) && !prevSpace && sb.Length > 0)
            {
                sb.Append(' ');
                prevSpace = true;
            }
        }
        return sb.ToString().Trim();
    }

    private static string SanitizeAscii(string? value, int maxLength)
    {
        var stripped = RemoveDiacritics((value ?? string.Empty).Trim());
        var sb = new StringBuilder();
        foreach (var ch in stripped)
        {
            if (ch >= 32 && ch <= 126)
                sb.Append(ch);
            if (sb.Length >= maxLength)
                break;
        }
        return sb.ToString().Trim();
    }

    private static string RemoveDiacritics(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(ch switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                _ => ch
            });
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    private void EnsureSchema()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS LandlordBankAccounts (
                LandlordId INTEGER PRIMARY KEY,
                BankCode TEXT NOT NULL,
                AccountNumber TEXT NOT NULL,
                AccountName TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }
}