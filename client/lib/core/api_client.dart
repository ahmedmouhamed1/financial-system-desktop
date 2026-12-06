import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../app/providers.dart';
import 'auth/token_store.dart';
import 'errors/api_exception.dart';

/// Base URL of the local API service. Section 17: the single-PC installer binds Kestrel to
/// https://localhost:5080. In LAN mode the URL comes from Settings (phase 6).
const String kDefaultApiBaseUrl = String.fromEnvironment(
  'API_BASE_URL',
  defaultValue: 'http://127.0.0.1:5080',
);

/// The address actually in use. [LocalApiBootstrap] changes it when it starts the bundled API on a free
/// port; it stays at [kDefaultApiBaseUrl] in developer runs and LAN mode.
abstract final class ApiEndpoint {
  static String baseUrl = kDefaultApiBaseUrl;
}

/// Thin wrapper over Dio: attaches the bearer token and the active language, retries once after a
/// refresh on 401, and surfaces [ApiException] for the Section 8 error envelope.
class ApiClient {
  ApiClient({
    required Dio dio,
    required TokenStore tokenStore,
    required Future<String> Function() languageCode,
    Future<void> Function()? onSessionExpired,
  })  : _dio = dio,
        _tokenStore = tokenStore,
        _languageCode = languageCode,
        _onSessionExpired = onSessionExpired {
    _dio
      ..options.baseUrl = '${ApiEndpoint.baseUrl}/api/v1'
      ..options.connectTimeout = const Duration(seconds: 10)
      ..options.receiveTimeout = const Duration(seconds: 30)
      ..options.headers['Content-Type'] = 'application/json';

    _dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          final token = await _tokenStore.readAccessToken();
          if (token != null && token.isNotEmpty) {
            options.headers['Authorization'] = 'Bearer $token';
          }

          options.headers['Accept-Language'] = await _languageCode();
          handler.next(options);
        },
        onError: (error, handler) async {
          if (error.response?.statusCode == 401 && error.requestOptions.path != '/auth/refresh') {
            final refreshed = await _tryRefresh();
            if (refreshed) {
              final clone = await _retry(error.requestOptions);
              if (clone != null) {
                handler.resolve(clone);
                return;
              }
            }

            await _onSessionExpired?.call();
          }

          handler.next(error);
        },
      ),
    );
  }

  final Dio _dio;
  final TokenStore _tokenStore;
  final Future<String> Function() _languageCode;
  final Future<void> Function()? _onSessionExpired;

  Dio get raw => _dio;

  Future<Response<dynamic>> get(String path, {Map<String, dynamic>? query}) =>
      _send(() => _dio.get<dynamic>(path, queryParameters: query));

  Future<Response<dynamic>> post(String path, {Object? body, Map<String, String>? headers}) =>
      _send(() => _dio.post<dynamic>(path, data: body, options: headers == null ? null : Options(headers: headers)));

  Future<Response<dynamic>> put(String path, {Object? body}) =>
      _send(() => _dio.put<dynamic>(path, data: body));

  Future<Response<dynamic>> patch(String path, {Object? body}) =>
      _send(() => _dio.patch<dynamic>(path, data: body));

  Future<Response<dynamic>> delete(String path) => _send(() => _dio.delete<dynamic>(path));

  /// Section 17, step 5: the app checks the service before showing the login screen.
  /// The health endpoint lives outside the /api/v1 base path, so an absolute URL is used.
  Future<bool> isHealthy() async {
    try {
      final response = await _dio.get<dynamic>('${ApiEndpoint.baseUrl}/health');
      return response.statusCode == 200;
    } on DioException {
      return false;
    }
  }

  Future<Response<dynamic>> _send(Future<Response<dynamic>> Function() action) async {
    try {
      return await action();
    } on DioException catch (error) {
      throw ApiException.fromDio(error);
    }
  }

  Future<bool> _tryRefresh() async {
    final refreshToken = await _tokenStore.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) {
      return false;
    }

    try {
      final response = await _dio.post<dynamic>(
        '/auth/refresh',
        data: {'refreshToken': refreshToken},
      );

      final data = response.data as Map<String, dynamic>;
      final access = data['accessToken'] as String?;
      final refresh = data['refreshToken'] as String?;
      if (access == null || refresh == null) {
        return false;
      }

      await _tokenStore.saveTokens(accessToken: access, refreshToken: refresh);
      return true;
    } on DioException {
      await _tokenStore.clear();
      return false;
    }
  }

  Future<Response<dynamic>?> _retry(RequestOptions options) async {
    try {
      return await _dio.fetch<dynamic>(options);
    } on DioException {
      return null;
    }
  }
}

final apiClientProvider = Provider<ApiClient>((ref) {
  final dio = ref.watch(dioProvider);
  final tokenStore = ref.watch(tokenStoreProvider);
  final language = ref.watch(activeLanguageCodeProvider);
  return ApiClient(
    dio: dio,
    tokenStore: tokenStore,
    languageCode: () async => language,
  );
});
