import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../../../core/errors/api_exception.dart';
import '../domain/auth_models.dart';

/// HTTP access to API-1..11 (Section 8.1 and 8.2).
class AuthApi {
  AuthApi(this._client);

  final ApiClient _client;

  Future<Session> createWorkspace({
    required String workspaceName,
    required String fullName,
    required String email,
    required String password,
  }) async {
    final response = await _client.post('/auth/workspaces', body: {
      'workspaceName': workspaceName,
      'fullName': fullName,
      'email': email,
      'password': password,
    });
    return Session.fromJson(response.data as Map<String, dynamic>);
  }

  Future<Session> login({
    required String workspaceCode,
    required String email,
    required String password,
  }) async {
    final response = await _client.post('/auth/login', body: {
      'workspaceCode': workspaceCode,
      'email': email,
      'password': password,
    });
    return Session.fromJson(response.data as Map<String, dynamic>);
  }

  Future<AccessRequestResult> requestAccess({
    required String workspaceCode,
    required String fullName,
    required String email,
    required String password,
  }) async {
    final response = await _client.post('/auth/request-access', body: {
      'workspaceCode': workspaceCode,
      'fullName': fullName,
      'email': email,
      'password': password,
    });
    return AccessRequestResult.fromJson(response.data as Map<String, dynamic>);
  }

  Future<void> logout(String refreshToken) async {
    await _client.post('/auth/logout', body: {'refreshToken': refreshToken});
  }

  /// API-4, used on startup to restore a session from a stored refresh token.
  Future<Session> refreshSession(String refreshToken) async {
    final response = await _client.post('/auth/refresh', body: {'refreshToken': refreshToken});
    return Session.fromJson(response.data as Map<String, dynamic>);
  }

  /// API-6. The controller maps ApiException codes; 403 here means the role lacks the permission.
  Future<List<AppUser>> listMembers({String? status}) async {
    final response = await _client.get('/users', query: status == null ? null : {'status': status});
    final list = response.data as List<dynamic>;
    return list.map((e) => AppUser.fromJson(e as Map<String, dynamic>)).toList(growable: false);
  }

  Future<AppUser> approve(String userId, UserRole role) async {
    final response = await _client.post('/users/$userId/approve', body: {'role': _roleName(role)});
    return AppUser.fromJson(response.data as Map<String, dynamic>);
  }

  Future<AppUser> reject(String userId, String? reason) async {
    final response = await _client.post('/users/$userId/reject', body: {'reason': reason});
    return AppUser.fromJson(response.data as Map<String, dynamic>);
  }

  Future<AppUser> createMember({
    required String fullName,
    required String email,
    required String password,
    required UserRole role,
  }) async {
    final response = await _client.post('/users', body: {
      'fullName': fullName,
      'email': email,
      'password': password,
      'role': _roleName(role),
    });
    return AppUser.fromJson(response.data as Map<String, dynamic>);
  }

  Future<AppUser> updateMember(String userId, {UserRole? role, bool? isActive}) async {
    final response = await _client.patch('/users/$userId', body: {
      if (role != null) 'role': _roleName(role),
      if (isActive != null) 'isActive': isActive,
    });
    return AppUser.fromJson(response.data as Map<String, dynamic>);
  }

  static String _roleName(UserRole role) => switch (role) {
        UserRole.host => 'Host',
        UserRole.admin => 'Admin',
        UserRole.staff => 'Staff',
        UserRole.cashier => 'Cashier',
      };

  /// Section 17, step 5: the login screen first checks that the local service is up.
  Future<bool> isServiceHealthy() => _client.isHealthy();

  String get baseUrl => ApiEndpoint.baseUrl;
}

final authApiProvider = Provider<AuthApi>((ref) => AuthApi(ref.watch(apiClientProvider)));

/// Maps a failed call to a message key the UI can localize.
String authErrorKey(ApiException error) => switch (error.code) {
      'INVALID_CREDENTIALS' => 'errorInvalidCredentials',
      'USER_PENDING_APPROVAL' => 'pendingApproval',
      'USER_REJECTED' => 'errorRejected',
      'USER_DISABLED' => 'errorDisabled',
      'ACCOUNT_LOCKED' => 'errorLocked',
      'EMAIL_ALREADY_USED' => 'errorEmailUsed',
      'WORKSPACE_NOT_FOUND' => 'errorWorkspaceNotFound',
      'VALIDATION_FAILED' => 'errorValidation',
      'NETWORK_ERROR' => 'networkError',
      _ => 'errorUnexpected',
    };
