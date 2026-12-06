import 'package:dio/dio.dart';

/// The Section 8 error envelope: { "code": "...", "message": "...", "details": {...} }.
///
/// The stable [code] is what the UI switches on; [message] is already localized by the API for the
/// language in the Accept-Language header.
class ApiException implements Exception {
  ApiException({
    required this.code,
    required this.message,
    this.details,
    this.statusCode,
  });

  factory ApiException.fromDio(DioException error) {
    final response = error.response;
    final data = response?.data;

    if (data is Map<String, dynamic>) {
      return ApiException(
        code: (data['code'] as String?) ?? 'UNEXPECTED_ERROR',
        message: (data['message'] as String?) ?? error.message ?? 'Unexpected error',
        details: data['details'] as Map<String, dynamic>?,
        statusCode: response?.statusCode,
      );
    }

    return ApiException(
      code: error.type == DioExceptionType.connectionError ? 'NETWORK_ERROR' : 'UNEXPECTED_ERROR',
      message: error.message ?? 'Unexpected error',
      statusCode: response?.statusCode,
    );
  }

  final String code;
  final String message;
  final Map<String, dynamic>? details;
  final int? statusCode;

  bool get isUnauthorized => statusCode == 401;

  bool get isNetworkError => code == 'NETWORK_ERROR';

  /// Field-level messages for API-1xx validation failures, ready for form error text.
  Map<String, String> get fieldErrors {
    final errors = details?['errors'];
    if (errors is! Map) {
      return const {};
    }

    return errors.map((key, value) => MapEntry(
          key.toString(),
          value is List && value.isNotEmpty ? value.first.toString() : value.toString(),
        ));
  }

  @override
  String toString() => 'ApiException($code): $message';
}
