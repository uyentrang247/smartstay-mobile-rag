import 'package:dio/dio.dart';

import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../models/chat_models.dart';

abstract class ChatRepository {
  Future<AskResponse> ask({
    required String question,
    String? previousQuestion,
  });

  Future<AskResponse> askGuest({
    required String question,
    String? previousQuestion,
  });

  Future<List<ChatTurn>> getHistory({int limit = 30});

  Future<void> clearHistory();
}

class HttpChatRepository implements ChatRepository {
  HttpChatRepository(this._api);

  final ApiClient _api;

  @override
  Future<AskResponse> ask({
    required String question,
    String? previousQuestion,
  }) =>
      _postAsk(
        endpoint: ApiEndpoints.ragAsk,
        question: question,
        previousQuestion: previousQuestion,
      );

  @override
  Future<AskResponse> askGuest({
    required String question,
    String? previousQuestion,
  }) =>
      _postAsk(
        endpoint: ApiEndpoints.ragGuestAsk,
        question: question,
        previousQuestion: previousQuestion,
      );

  Future<AskResponse> _postAsk({
    required String endpoint,
    required String question,
    String? previousQuestion,
  }) async {
    try {
      final response = await _api.dio.post<Map<String, dynamic>>(
        endpoint,
        data: {
          'question': question,
          if (previousQuestion != null && previousQuestion.trim().isNotEmpty)
            'previousQuestion': previousQuestion.trim(),
        },
        options: Options(receiveTimeout: const Duration(seconds: 120)),
      );
      final data = _unwrapMap(response.data);
      return AskResponse.fromJson(data);
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<List<ChatTurn>> getHistory({int limit = 30}) async {
    try {
      final response = await _api.dio.get<Map<String, dynamic>>(
        ApiEndpoints.ragHistory,
        queryParameters: {'limit': limit},
      );
      final body = response.data;
      if (body == null || body['success'] == false) {
        throw Exception(body?['message'] ?? 'Không tải được lịch sử trò chuyện.');
      }
      final list = body['data'] as List<dynamic>? ?? const [];
      return list
          .whereType<Map<String, dynamic>>()
          .map(ChatTurn.fromHistoryJson)
          .toList();
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<void> clearHistory() async {
    try {
      final response = await _api.dio.delete<Map<String, dynamic>>(
        ApiEndpoints.ragHistory,
      );
      final body = response.data;
      if (body != null && body['success'] == false) {
        throw Exception(body['message'] ?? 'Không xóa được lịch sử trò chuyện.');
      }
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  Map<String, dynamic> _unwrapMap(Map<String, dynamic>? body) {
    if (body == null || body['success'] == false) {
      throw Exception(body?['message'] ?? 'Yêu cầu tới trợ lý AI thất bại.');
    }
    final data = body['data'];
    if (data is Map<String, dynamic>) return data;
    throw Exception('Dữ liệu phản hồi từ trợ lý AI không hợp lệ.');
  }

  String _extractError(DioException e) {
    final data = e.response?.data;
    if (data is Map<String, dynamic> && data['message'] is String) {
      return data['message'] as String;
    }
    return 'Không kết nối được tới máy chủ. Vui lòng thử lại.';
  }
}
