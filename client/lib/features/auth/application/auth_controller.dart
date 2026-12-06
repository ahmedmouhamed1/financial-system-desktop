import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/auth/token_store.dart';
import '../../../core/errors/api_exception.dart';
import '../data/auth_api.dart';
import '../domain/auth_models.dart';

/// Authentication state. [errorKey] is a localization key, never a rendered string (Section 9.1).
class AuthState {
  const AuthState({this.session, this.busy = false, this.restoring = true, this.errorKey});

  final Session? session;
  final bool busy;
  final bool restoring;
  final String? errorKey;

  bool get isAuthenticated => session != null;

  AppUser? get user => session?.user;

  AuthState copyWith({Session? session, bool? busy, bool? restoring, String? errorKey, bool clearError = false}) =>
      AuthState(
        session: session ?? this.session,
        busy: busy ?? this.busy,
        restoring: restoring ?? this.restoring,
        errorKey: clearError ? null : (errorKey ?? this.errorKey),
      );
}

/// FR-AUTH-1..6 orchestration: forms call these methods, the router reacts to the state.
class AuthController extends StateNotifier<AuthState> {
  AuthController(this._api, this._tokenStore) : super(const AuthState()) {
    _restoreSession();
  }

  final AuthApi _api;
  final TokenStore _tokenStore;

  /// FR-AUTH-6: a stored refresh token restores the session on the next launch.
  Future<void> _restoreSession() async {
    final refreshToken = await _tokenStore.readRefreshToken();
    if (refreshToken == null || refreshToken.isEmpty) {
      state = const AuthState(restoring: false);
      return;
    }

    try {
      final session = await _api.refreshSession(refreshToken);
      await _tokenStore.saveTokens(accessToken: session.accessToken, refreshToken: session.refreshToken);
      state = AuthState(session: session, restoring: false);
    } on ApiException {
      await _tokenStore.clear();
      state = const AuthState(restoring: false);
    }
  }

  Future<bool> createWorkspace({
    required String workspaceName,
    required String fullName,
    required String email,
    required String password,
  }) =>
      _run(() => _api.createWorkspace(
            workspaceName: workspaceName,
            fullName: fullName,
            email: email,
            password: password,
          ));

  Future<bool> login({
    required String workspaceCode,
    required String email,
    required String password,
  }) async {
    state = state.copyWith(busy: true, clearError: true);
    try {
      final session = await _api.login(workspaceCode: workspaceCode, email: email, password: password);
      await _tokenStore.saveTokens(accessToken: session.accessToken, refreshToken: session.refreshToken);
      // FR-AUTH-7: remember the workspace code, never the password.
      await _tokenStore.saveRememberedWorkspaceCode(session.workspaceCode);
      state = AuthState(session: session, restoring: false);
      return true;
    } on ApiException catch (error) {
      state = state.copyWith(busy: false, errorKey: authErrorKey(error));
      return false;
    }
  }

  Future<AccessRequestResult?> requestAccess({
    required String workspaceCode,
    required String fullName,
    required String email,
    required String password,
  }) async {
    state = state.copyWith(busy: true, clearError: true);
    try {
      final result = await _api.requestAccess(
        workspaceCode: workspaceCode,
        fullName: fullName,
        email: email,
        password: password,
      );
      state = state.copyWith(busy: false);
      return result;
    } on ApiException catch (error) {
      state = state.copyWith(busy: false, errorKey: authErrorKey(error));
      return null;
    }
  }

  /// FR-AUTH-6: logout clears secure storage and returns to the login screen.
  Future<void> logout() async {
    final refreshToken = state.session?.refreshToken;
    if (refreshToken != null) {
      try {
        await _api.logout(refreshToken);
      } on ApiException {
        // Local logout must succeed even when the service is unreachable.
      }
    }

    await _tokenStore.clear();
    state = const AuthState(restoring: false);
  }

  void clearError() => state = state.copyWith(clearError: true);

  Future<bool> _run(Future<Session> Function() call) async {
    state = state.copyWith(busy: true, clearError: true);
    try {
      final session = await call();
      await _tokenStore.saveTokens(accessToken: session.accessToken, refreshToken: session.refreshToken);
      await _tokenStore.saveRememberedWorkspaceCode(session.workspaceCode);
      state = AuthState(session: session, restoring: false);
      return true;
    } on ApiException catch (error) {
      state = state.copyWith(busy: false, errorKey: authErrorKey(error));
      return false;
    }
  }
}

final authControllerProvider = StateNotifierProvider<AuthController, AuthState>(
  (ref) => AuthController(ref.watch(authApiProvider), ref.watch(tokenStoreProvider)),
);
