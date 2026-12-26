import '../../../core/constants/api_endpoints.dart';
import '../../../core/network/api_client.dart';

class NotificationRepository {
  NotificationRepository(this.client);

  final ApiClient client;
  static const endpoint = ApiEndpoints.notifications;

  Future<int> unreadCount() async {
    final response = await client.dio.get<Map<String, dynamic>>(
      '$endpoint/unread-count',
    );
    return (response.data!['data'] as Map<String, dynamic>)['count'] as int;
  }

  Future<List<Map<String, dynamic>>> list() async {
    final response = await client.dio.get<Map<String, dynamic>>(endpoint);
    return (response.data!['data'] as List).cast<Map<String, dynamic>>();
  }

  Future<void> markRead(int id) async {
    await client.dio.patch<void>('$endpoint/$id/read');
  }
}
