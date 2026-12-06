import 'package:flutter/foundation.dart';

/// Roles from Section 3 plus Cashier. The wire format is the enum name ("Host", "Admin", "Staff", "Cashier").
enum UserRole {
  host,
  admin,
  staff,

  /// Till operator: sells only, never sees cost prices or back-office screens.
  cashier;

  static UserRole fromApi(String value) => switch (value.toLowerCase()) {
        'host' => UserRole.host,
        'admin' => UserRole.admin,
        'cashier' => UserRole.cashier,
        _ => UserRole.staff,
      };

  bool get canManageUsers => this == UserRole.host || this == UserRole.admin;

  bool get canVoidTransactions => this == UserRole.host || this == UserRole.admin;

  bool get isCashier => this == UserRole.cashier;

  /// The manager (owner or admin) adds and edits items, receives stock and makes barcodes.
  bool get canManageStock => this == UserRole.host || this == UserRole.admin;
}

/// FR-AUTH-3/4: accounts are Pending until approved.
enum UserStatus {
  pending,
  active,
  rejected,
  disabled;

  static UserStatus fromApi(String value) => switch (value.toLowerCase()) {
        'active' => UserStatus.active,
        'rejected' => UserStatus.rejected,
        'disabled' => UserStatus.disabled,
        _ => UserStatus.pending,
      };
}

@immutable
class AppUser {
  const AppUser({
    required this.id,
    required this.fullName,
    required this.email,
    required this.role,
    required this.status,
    this.rejectionReason,
    this.approvedAtUtc,
  });

  factory AppUser.fromJson(Map<String, dynamic> json) => AppUser(
        id: json['id'] as String,
        fullName: json['fullName'] as String? ?? '',
        email: json['email'] as String? ?? '',
        role: UserRole.fromApi(json['role'] as String? ?? 'Staff'),
        status: UserStatus.fromApi(json['status'] as String? ?? 'Pending'),
        rejectionReason: json['rejectionReason'] as String?,
        approvedAtUtc: json['approvedAtUtc'] == null ? null : DateTime.parse(json['approvedAtUtc'] as String),
      );

  final String id;
  final String fullName;
  final String email;
  final UserRole role;
  final UserStatus status;
  final String? rejectionReason;
  final DateTime? approvedAtUtc;
}

/// Result of login / workspace creation / refresh: tokens plus the signed-in user.
@immutable
class Session {
  const Session({
    required this.accessToken,
    required this.refreshToken,
    required this.workspaceCode,
    required this.user,
  });

  factory Session.fromJson(Map<String, dynamic> json) => Session(
        accessToken: json['accessToken'] as String,
        refreshToken: json['refreshToken'] as String,
        workspaceCode: json['workspaceCode'] as String? ?? '',
        user: AppUser.fromJson(json['user'] as Map<String, dynamic>),
      );

  final String accessToken;
  final String refreshToken;
  final String workspaceCode;
  final AppUser user;
}

/// Result of API-3: the request is stored and awaits approval.
@immutable
class AccessRequestResult {
  const AccessRequestResult({required this.userId, required this.workspaceName});

  factory AccessRequestResult.fromJson(Map<String, dynamic> json) => AccessRequestResult(
        userId: json['userId'] as String,
        workspaceName: json['workspaceName'] as String? ?? '',
      );

  final String userId;
  final String workspaceName;
}
