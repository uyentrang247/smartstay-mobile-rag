class BankOption {
  const BankOption({
    required this.code,
    required this.bin,
    required this.name,
  });

  final String code;
  final String bin;
  final String name;

  factory BankOption.fromJson(Map<String, dynamic> json) => BankOption(
        code: json['code'] as String? ?? '',
        bin: json['bin'] as String? ?? '',
        name: json['name'] as String? ?? '',
      );
}

class LandlordBankAccount {
  const LandlordBankAccount({
    required this.landlordId,
    required this.bankCode,
    required this.bankBin,
    required this.bankName,
    required this.accountNumber,
    required this.accountName,
    required this.updatedAt,
  });

  final int landlordId;
  final String bankCode;
  final String bankBin;
  final String bankName;
  final String accountNumber;
  final String accountName;
  final DateTime updatedAt;

  factory LandlordBankAccount.fromJson(Map<String, dynamic> json) =>
      LandlordBankAccount(
        landlordId: (json['landlordId'] as num?)?.toInt() ?? 0,
        bankCode: json['bankCode'] as String? ?? '',
        bankBin: json['bankBin'] as String? ?? '',
        bankName: json['bankName'] as String? ?? '',
        accountNumber: json['accountNumber'] as String? ?? '',
        accountName: json['accountName'] as String? ?? '',
        updatedAt:
            DateTime.tryParse(json['updatedAt'] as String? ?? '') ??
                DateTime.now(),
      );
}

class MonthlyMeterItem {
  const MonthlyMeterItem({
    required this.contractId,
    required this.roomId,
    required this.roomCode,
    required this.floor,
    required this.tenantName,
    required this.tenantPhone,
    this.meterReadingId,
    required this.isRecorded,
    required this.oldElectricity,
    this.newElectricity,
    required this.oldWater,
    this.newWater,
    required this.roomRent,
    required this.electricityPrice,
    required this.waterPrice,
    required this.serviceFee,
    this.invoiceId,
    this.invoiceCode,
    this.invoiceStatus,
    this.invoiceTotal,
    required this.canEdit,
    this.editLockReason,
  });

  final int contractId;
  final int roomId;
  final String roomCode;
  final int floor;
  final String tenantName;
  final String tenantPhone;
  final int? meterReadingId;
  final bool isRecorded;
  final int oldElectricity;
  final int? newElectricity;
  final int oldWater;
  final int? newWater;
  final double roomRent;
  final double electricityPrice;
  final double waterPrice;
  final double serviceFee;
  final int? invoiceId;
  final String? invoiceCode;
  final String? invoiceStatus;
  final double? invoiceTotal;
  final bool canEdit;
  final String? editLockReason;

  bool get hasInvoice => invoiceId != null;
  bool get isPaid => invoiceStatus == 'PAID';

  factory MonthlyMeterItem.fromJson(Map<String, dynamic> json) =>
      MonthlyMeterItem(
        contractId: (json['contractId'] as num).toInt(),
        roomId: (json['roomId'] as num).toInt(),
        roomCode: json['roomCode'] as String? ?? '',
        floor: (json['floor'] as num?)?.toInt() ?? 1,
        tenantName: json['tenantName'] as String? ?? '',
        tenantPhone: json['tenantPhone'] as String? ?? '',
        meterReadingId: (json['meterReadingId'] as num?)?.toInt(),
        isRecorded: json['isRecorded'] as bool? ?? false,
        oldElectricity: (json['oldElectricity'] as num?)?.toInt() ?? 0,
        newElectricity: (json['newElectricity'] as num?)?.toInt(),
        oldWater: (json['oldWater'] as num?)?.toInt() ?? 0,
        newWater: (json['newWater'] as num?)?.toInt(),
        roomRent: (json['roomRent'] as num?)?.toDouble() ?? 0,
        electricityPrice: (json['electricityPrice'] as num?)?.toDouble() ?? 0,
        waterPrice: (json['waterPrice'] as num?)?.toDouble() ?? 0,
        serviceFee: (json['serviceFee'] as num?)?.toDouble() ?? 0,
        invoiceId: (json['invoiceId'] as num?)?.toInt(),
        invoiceCode: json['invoiceCode'] as String?,
        invoiceStatus: json['invoiceStatus'] as String?,
        invoiceTotal: (json['invoiceTotal'] as num?)?.toDouble(),
        canEdit: json['canEdit'] as bool? ?? true,
        editLockReason: json['editLockReason'] as String?,
      );
}

class UpsertMeterResult {
  const UpsertMeterResult({
    required this.meterReadingId,
    required this.contractId,
    required this.year,
    required this.month,
    required this.oldElectricity,
    required this.newElectricity,
    required this.oldWater,
    required this.newWater,
    required this.electricityUsage,
    required this.waterUsage,
    required this.estimatedTotal,
    required this.invoiceRecalculated,
    this.updatedInvoiceId,
    this.updatedInvoiceTotal,
  });

  final int meterReadingId;
  final int contractId;
  final int year;
  final int month;
  final int oldElectricity;
  final int newElectricity;
  final int oldWater;
  final int newWater;
  final int electricityUsage;
  final int waterUsage;
  final double estimatedTotal;
  final bool invoiceRecalculated;
  final int? updatedInvoiceId;
  final double? updatedInvoiceTotal;

  factory UpsertMeterResult.fromJson(Map<String, dynamic> json) =>
      UpsertMeterResult(
        meterReadingId: (json['meterReadingId'] as num).toInt(),
        contractId: (json['contractId'] as num).toInt(),
        year: (json['year'] as num).toInt(),
        month: (json['month'] as num).toInt(),
        oldElectricity: (json['oldElectricity'] as num).toInt(),
        newElectricity: (json['newElectricity'] as num).toInt(),
        oldWater: (json['oldWater'] as num).toInt(),
        newWater: (json['newWater'] as num).toInt(),
        electricityUsage: (json['electricityUsage'] as num).toInt(),
        waterUsage: (json['waterUsage'] as num).toInt(),
        estimatedTotal: (json['estimatedTotal'] as num).toDouble(),
        invoiceRecalculated: json['invoiceRecalculated'] as bool? ?? false,
        updatedInvoiceId: (json['updatedInvoiceId'] as num?)?.toInt(),
        updatedInvoiceTotal: (json['updatedInvoiceTotal'] as num?)?.toDouble(),
      );
}

class VietQrInfo {
  const VietQrInfo({
    required this.isConfigured,
    required this.bankCode,
    required this.bankName,
    required this.bankBin,
    required this.accountNumber,
    required this.accountName,
    required this.amount,
    required this.transferContent,
    required this.qrPayload,
  });

  final bool isConfigured;
  final String bankCode;
  final String bankName;
  final String bankBin;
  final String accountNumber;
  final String accountName;
  final double amount;
  final String transferContent;
  final String qrPayload;

  factory VietQrInfo.fromJson(Map<String, dynamic> json) => VietQrInfo(
        isConfigured: json['isConfigured'] as bool? ?? false,
        bankCode: json['bankCode'] as String? ?? '',
        bankName: json['bankName'] as String? ?? '',
        bankBin: json['bankBin'] as String? ?? '',
        accountNumber: json['accountNumber'] as String? ?? '',
        accountName: json['accountName'] as String? ?? '',
        amount: (json['amount'] as num?)?.toDouble() ?? 0,
        transferContent: json['transferContent'] as String? ?? '',
        qrPayload: json['qrPayload'] as String? ?? '',
      );
}

class InvoiceSummary {
  const InvoiceSummary({
    required this.id,
    required this.contractId,
    required this.code,
    required this.roomCode,
    required this.tenantName,
    required this.year,
    required this.month,
    required this.total,
    required this.status,
    this.paidAt,
    required this.createdAt,
  });

  final int id;
  final int contractId;
  final String code;
  final String roomCode;
  final String tenantName;
  final int year;
  final int month;
  final double total;
  final String status;
  final DateTime? paidAt;
  final DateTime createdAt;

  bool get isPaid => status == 'PAID';

  factory InvoiceSummary.fromJson(Map<String, dynamic> json) => InvoiceSummary(
        id: (json['id'] as num).toInt(),
        contractId: (json['contractId'] as num).toInt(),
        code: json['code'] as String? ?? '',
        roomCode: json['roomCode'] as String? ?? '',
        tenantName: json['tenantName'] as String? ?? '',
        year: (json['year'] as num).toInt(),
        month: (json['month'] as num).toInt(),
        total: (json['total'] as num).toDouble(),
        status: json['status'] as String? ?? 'UNPAID',
        paidAt: json['paidAt'] != null
            ? DateTime.tryParse(json['paidAt'] as String)
            : null,
        createdAt:
            DateTime.tryParse(json['createdAt'] as String? ?? '') ??
                DateTime.now(),
      );
}

class InvoiceDetail {
  const InvoiceDetail({
    required this.id,
    required this.contractId,
    required this.meterReadingId,
    required this.code,
    required this.hostelName,
    required this.roomCode,
    required this.floor,
    required this.tenantName,
    required this.tenantPhone,
    required this.year,
    required this.month,
    required this.oldElectricity,
    required this.newElectricity,
    required this.electricityUsage,
    required this.electricityPrice,
    required this.electricityAmount,
    required this.oldWater,
    required this.newWater,
    required this.waterUsage,
    required this.waterPrice,
    required this.waterAmount,
    required this.roomRent,
    required this.serviceFee,
    required this.total,
    required this.status,
    this.paidAt,
    required this.createdAt,
    required this.vietQr,
  });

  final int id;
  final int contractId;
  final int meterReadingId;
  final String code;
  final String hostelName;
  final String roomCode;
  final int floor;
  final String tenantName;
  final String tenantPhone;
  final int year;
  final int month;
  final int oldElectricity;
  final int newElectricity;
  final int electricityUsage;
  final double electricityPrice;
  final double electricityAmount;
  final int oldWater;
  final int newWater;
  final int waterUsage;
  final double waterPrice;
  final double waterAmount;
  final double roomRent;
  final double serviceFee;
  final double total;
  final String status;
  final DateTime? paidAt;
  final DateTime createdAt;
  final VietQrInfo vietQr;

  bool get isPaid => status == 'PAID';

  factory InvoiceDetail.fromJson(Map<String, dynamic> json) => InvoiceDetail(
        id: (json['id'] as num).toInt(),
        contractId: (json['contractId'] as num).toInt(),
        meterReadingId: (json['meterReadingId'] as num).toInt(),
        code: json['code'] as String? ?? '',
        hostelName: json['hostelName'] as String? ?? '',
        roomCode: json['roomCode'] as String? ?? '',
        floor: (json['floor'] as num?)?.toInt() ?? 1,
        tenantName: json['tenantName'] as String? ?? '',
        tenantPhone: json['tenantPhone'] as String? ?? '',
        year: (json['year'] as num).toInt(),
        month: (json['month'] as num).toInt(),
        oldElectricity: (json['oldElectricity'] as num).toInt(),
        newElectricity: (json['newElectricity'] as num).toInt(),
        electricityUsage: (json['electricityUsage'] as num).toInt(),
        electricityPrice: (json['electricityPrice'] as num).toDouble(),
        electricityAmount: (json['electricityAmount'] as num).toDouble(),
        oldWater: (json['oldWater'] as num).toInt(),
        newWater: (json['newWater'] as num).toInt(),
        waterUsage: (json['waterUsage'] as num).toInt(),
        waterPrice: (json['waterPrice'] as num).toDouble(),
        waterAmount: (json['waterAmount'] as num).toDouble(),
        roomRent: (json['roomRent'] as num).toDouble(),
        serviceFee: (json['serviceFee'] as num).toDouble(),
        total: (json['total'] as num).toDouble(),
        status: json['status'] as String? ?? 'UNPAID',
        paidAt: json['paidAt'] != null
            ? DateTime.tryParse(json['paidAt'] as String)
            : null,
        createdAt:
            DateTime.tryParse(json['createdAt'] as String? ?? '') ??
                DateTime.now(),
        vietQr: VietQrInfo.fromJson(
          (json['vietQr'] as Map<String, dynamic>?) ?? const {},
        ),
      );
}

class BatchGenerateResult {
  const BatchGenerateResult({
    required this.createdCount,
    required this.skippedAlreadyInvoiced,
    required this.skippedMissingMeter,
    required this.createdInvoices,
  });

  final int createdCount;
  final int skippedAlreadyInvoiced;
  final int skippedMissingMeter;
  final List<InvoiceSummary> createdInvoices;

  factory BatchGenerateResult.fromJson(Map<String, dynamic> json) =>
      BatchGenerateResult(
        createdCount: (json['createdCount'] as num?)?.toInt() ?? 0,
        skippedAlreadyInvoiced:
            (json['skippedAlreadyInvoiced'] as num?)?.toInt() ?? 0,
        skippedMissingMeter:
            (json['skippedMissingMeter'] as num?)?.toInt() ?? 0,
        createdInvoices: (json['createdInvoices'] as List<dynamic>? ?? const [])
            .whereType<Map<String, dynamic>>()
            .map(InvoiceSummary.fromJson)
            .toList(),
      );
}

String formatVnd(num value) {
  final digits = value.round().toString();
  final formatted = digits.replaceAllMapped(
    RegExp(r'(\d)(?=(\d{3})+$)'),
    (m) => '${m[1]}.',
  );
  return '$formatted đ';
}

String formatPeriod(int month, int year) =>
    'Tháng ${month.toString().padLeft(2, '0')}/$year';

String formatDateTime(DateTime date) {
  final d = date.toLocal();
  final dd = d.day.toString().padLeft(2, '0');
  final mm = d.month.toString().padLeft(2, '0');
  final hh = d.hour.toString().padLeft(2, '0');
  final min = d.minute.toString().padLeft(2, '0');
  return '$dd/$mm/${d.year} $hh:$min';
}