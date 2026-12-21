import 'package:dio/dio.dart';

import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';
import '../../../core/services/file_picker_service.dart';
import '../models/knowledge_models.dart';

abstract class KnowledgeRepository {
  Future<List<KnowledgeDocument>> listDocuments({bool includeArchived = false});

  Future<KnowledgeDocumentDetail> getDocumentDetail(int id);

  Future<KnowledgeStats> getStats();

  Future<List<UnansweredQuestion>> getUnanswered({int limit = 50});

  Future<KnowledgeDocument> ingestText({
    required String title,
    required String content,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  });

  Future<KnowledgeDocument> uploadFile({
    required PickedKnowledgeFile file,
    String? title,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  });

  Future<void> deleteDocument(int id);
}

class HttpKnowledgeRepository implements KnowledgeRepository {
  HttpKnowledgeRepository(this._api);

  final ApiClient _api;

  @override
  Future<List<KnowledgeDocument>> listDocuments({
    bool includeArchived = false,
  }) async {
    try {
      final response = await _api.dio.get<Map<String, dynamic>>(
        ApiEndpoints.ragDocuments,
        queryParameters: {'includeArchived': includeArchived},
      );
      final list = _unwrapList(response.data);
      return list
          .whereType<Map<String, dynamic>>()
          .map(KnowledgeDocument.fromJson)
          .toList();
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<KnowledgeDocumentDetail> getDocumentDetail(int id) async {
    try {
      final response = await _api.dio.get<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/$id',
      );
      return KnowledgeDocumentDetail.fromJson(_unwrapMap(response.data));
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<KnowledgeStats> getStats() async {
    try {
      final response = await _api.dio.get<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/stats',
      );
      return KnowledgeStats.fromJson(_unwrapMap(response.data));
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<List<UnansweredQuestion>> getUnanswered({int limit = 50}) async {
    try {
      final response = await _api.dio.get<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/unanswered',
        queryParameters: {'limit': limit},
      );
      final list = _unwrapList(response.data);
      return list
          .whereType<Map<String, dynamic>>()
          .map(UnansweredQuestion.fromJson)
          .toList();
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<KnowledgeDocument> ingestText({
    required String title,
    required String content,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  }) async {
    try {
      final response = await _api.dio.post<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/text',
        data: {
          'title': title.trim(),
          'category': category,
          'content': content.trim(),
          'chunkStrategy': chunkStrategy,
        },
      );
      return KnowledgeDocument.fromJson(_unwrapMap(response.data));
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<KnowledgeDocument> uploadFile({
    required PickedKnowledgeFile file,
    String? title,
    String category = 'NOI_QUY',
    String chunkStrategy = 'StructureAware',
  }) async {
    try {
      final MultipartFile multipart;
      if (file.bytes != null) {
        multipart = MultipartFile.fromBytes(
          file.bytes!,
          filename: file.fileName,
        );
      } else if (file.path != null) {
        multipart = await MultipartFile.fromFile(
          file.path!,
          filename: file.fileName,
        );
      } else {
        throw Exception('Không đọc được nội dung tệp đã chọn.');
      }

      final formData = FormData.fromMap({
        'file': multipart,
        if (title != null && title.trim().isNotEmpty) 'title': title.trim(),
        'category': category,
        'chunkStrategy': chunkStrategy,
      });

      final response = await _api.dio.post<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/upload',
        data: formData,
      );
      return KnowledgeDocument.fromJson(_unwrapMap(response.data));
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  @override
  Future<void> deleteDocument(int id) async {
    try {
      final response = await _api.dio.delete<Map<String, dynamic>>(
        '${ApiEndpoints.ragDocuments}/$id',
      );
      final body = response.data;
      if (body != null && body['success'] == false) {
        throw Exception(body['message'] ?? 'Không xóa được tài liệu nội quy.');
      }
    } on DioException catch (e) {
      throw Exception(_extractError(e));
    }
  }

  Map<String, dynamic> _unwrapMap(Map<String, dynamic>? body) {
    if (body == null || body['success'] == false) {
      throw Exception(body?['message'] ?? 'Yêu cầu kho nội quy thất bại.');
    }
    final data = body['data'];
    if (data is Map<String, dynamic>) return data;
    throw Exception('Dữ liệu kho nội quy không hợp lệ.');
  }

  List<dynamic> _unwrapList(Map<String, dynamic>? body) {
    if (body == null || body['success'] == false) {
      throw Exception(body?['message'] ?? 'Không tải được dữ liệu kho nội quy.');
    }
    final data = body['data'];
    if (data is List<dynamic>) return data;
    return const [];
  }

  String _extractError(DioException e) {
    final data = e.response?.data;
    if (data is Map<String, dynamic> && data['message'] is String) {
      return data['message'] as String;
    }
    return 'Không kết nối được tới máy chủ. Vui lòng thử lại.';
  }
}
