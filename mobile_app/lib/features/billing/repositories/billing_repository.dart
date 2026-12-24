import 'package:dio/dio.dart';

import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../models/billing_models.dart';

class BillingException implements Exception {
  const BillingException(this.message);
  final String message;

  @override
  String toString() => message;
}

abstract class BillingRepository {
  Future<List<BankOption>> getSupportedBanks();
  Future<LandlordBankAccount?> getMyBankAccount();
  Future<LandlordBankAccount> saveMyBankAccount({
    required String bankCode,
    required String accountNumber,
    required String accountName,
  });

  Future<List<MonthlyMeterItem>> getMonthlyMeters({
    required int year,
    required int month,
  });

  Future<UpsertMeterResult> upsertMeterReading({
    required int contractId,
    required int year,
    required int month,
    required int newElectricity,
    required int newWater,
  });

  Future<List<InvoiceSummary>> getInvoices({
    int? year,
    int? month,
    String? status,
  });

  Future<InvoiceDetail> getInvoiceDetail(int id);

  Future<InvoiceDetail> generateSingleInvoice({
    required int contractId,
    required int year,
    required int month,
  });

  Future<BatchGenerateResult> generateBatchInvoices({
    required int year,
    required int month,
  });

  Future<InvoiceDetail> markInvoicePaid(int id);
}

class HttpBillingRepository implements BillingRepository {
  HttpBillingRepository(this._api);

  final ApiClient _api;

  @override
  Future<List<BankOption>> getSupportedBanks() => _guard(() async {
        final res = await _api.dio.get<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/banks',
        );
        return _unwrapList(res.data).map(BankOption.fromJson).toList();
      });

  @override
  Future<LandlordBankAccount?> getMyBankAccount() => _guard(() async {
        final res = await _api.dio.get<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/bank-account',
        );
        final data = res.data?['data'];
        if (data is Map<String, dynamic>) {
          return LandlordBankAccount.fromJson(data);
        }
        return null;
      });

  @override
  Future<LandlordBankAccount> saveMyBankAccount({
    required String bankCode,
    required String accountNumber,
    required String accountName,
  }) =>
      _guard(() async {
        final res = await _api.dio.put<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/bank-account',
          data: {
            'bankCode': bankCode,
            'accountNumber': accountNumber.trim(),
            'accountName': accountName.trim(),
          },
        );
        return LandlordBankAccount.fromJson(_unwrapMap(res.data));
      });

  @override
  Future<List<MonthlyMeterItem>> getMonthlyMeters({
    required int year,
    required int month,
  }) =>
      _guard(() async {
        final res = await _api.dio.get<Map<String, dynamic>>(
          ApiEndpoints.meterReadings,
          queryParameters: {'year': year, 'month': month},
        );
        return _unwrapList(res.data).map(MonthlyMeterItem.fromJson).toList();
      });

  @override
  Future<UpsertMeterResult> upsertMeterReading({
    required int contractId,
    required int year,
    required int month,
    required int newElectricity,
    required int newWater,
  }) =>
      _guard(() async {
        final res = await _api.dio.post<Map<String, dynamic>>(
          ApiEndpoints.meterReadings,
          data: {
            'contractId': contractId,
            'year': year,
            'month': month,
            'newElectricity': newElectricity,
            'newWater': newWater,
          },
        );
        return UpsertMeterResult.fromJson(_unwrapMap(res.data));
      });

  @override
  Future<List<InvoiceSummary>> getInvoices({
    int? year,
    int? month,
    String? status,
  }) =>
      _guard(() async {
        final res = await _api.dio.get<Map<String, dynamic>>(
          ApiEndpoints.invoices,
          queryParameters: {
            'year': ?year,
            'month': ?month,
            'status': ?status,
          },
        );
        return _unwrapList(res.data).map(InvoiceSummary.fromJson).toList();
      });

  @override
  Future<InvoiceDetail> getInvoiceDetail(int id) => _guard(() async {
        final res = await _api.dio.get<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/$id',
        );
        return InvoiceDetail.fromJson(_unwrapMap(res.data));
      });

  @override
  Future<InvoiceDetail> generateSingleInvoice({
    required int contractId,
    required int year,
    required int month,
  }) =>
      _guard(() async {
        final res = await _api.dio.post<Map<String, dynamic>>(
          ApiEndpoints.invoices,
          data: {
            'contractId': contractId,
            'year': year,
            'month': month,
          },
        );
        return InvoiceDetail.fromJson(_unwrapMap(res.data));
      });

  @override
  Future<BatchGenerateResult> generateBatchInvoices({
    required int year,
    required int month,
  }) =>
      _guard(() async {
        final res = await _api.dio.post<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/batch',
          data: {'year': year, 'month': month},
        );
        return BatchGenerateResult.fromJson(_unwrapMap(res.data));
      });

  @override
  Future<InvoiceDetail> markInvoicePaid(int id) => _guard(() async {
        final res = await _api.dio.patch<Map<String, dynamic>>(
          '${ApiEndpoints.invoices}/$id/pay',
        );
        return InvoiceDetail.fromJson(_unwrapMap(res.data));
      });

  static Map<String, dynamic> _unwrapMap(Map<String, dynamic>? body) {
    if (body == null || body['success'] == false) {
      throw BillingException(
        body?['message'] as String? ?? 'Yêu cầu thất bại.',
      );
    }
    final data = body['data'];
    if (data is Map<String, dynamic>) return data;
    throw const BillingException('Dữ liệu phản hồi không hợp lệ.');
  }

  static List<Map<String, dynamic>> _unwrapList(Map<String, dynamic>? body) {
    if (body == null || body['success'] == false) {
      throw BillingException(
        body?['message'] as String? ?? 'Không tải được dữ liệu.',
      );
    }
    final data = body['data'];
    if (data is List<dynamic>) {
      return data.whereType<Map<String, dynamic>>().toList();
    }
    return const [];
  }

  static Future<T> _guard<T>(Future<T> Function() action) async {
    try {
      return await action();
    } on BillingException {
      rethrow;
    } on DioException catch (e) {
      final data = e.response?.data;
      if (data is Map<String, dynamic> && data['message'] is String) {
        final msg = (data['message'] as String).trim();
        if (msg.isNotEmpty) throw BillingException(msg);
      }
      throw BillingException(switch (e.response?.statusCode) {
        null => 'Không kết nối được máy chủ. Vui lòng kiểm tra mạng.',
        401 => 'Phiên đăng nhập đã hết hạn.',
        403 => 'Bạn không có quyền thực hiện thao tác này.',
        _ => 'Có lỗi xảy ra, vui lòng thử lại.',
      });
    }
  }
}