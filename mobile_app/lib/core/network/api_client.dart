import 'package:dio/dio.dart';
import '../config/app_config.dart';
import '../session/contract_status_sync.dart';
import '../session/session_store.dart';

class ApiClient {
  ApiClient(SessionStore session)
      : dio = Dio(BaseOptions(
          baseUrl: AppConfig.baseUrl,
          connectTimeout: AppConfig.connectTimeout,
          receiveTimeout: AppConfig.receiveTimeout,
        )) {
    dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
      final token = session.token;
      if (token != null) options.headers['Authorization'] = 'Bearer $token';
      handler.next(options);
    }, onError: (error, handler) async {
      if (error.response?.statusCode == 401) await session.signOut();
      handler.next(error);
      await syncContractOnForbidden(error, session, dio);
    }));
  }

  final Dio dio;
}
