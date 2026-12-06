import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../domain/dashboard_models.dart';

/// HTTP access to API-31..33.
class ReportsApi {
  ReportsApi(this._client);

  final ApiClient _client;

  Future<DashboardData> dashboard() async {
    final response = await _client.get('/dashboard');
    return DashboardData.fromJson(response.data as Map<String, dynamic>);
  }

  Future<WorkspaceSettings> settings() async {
    final response = await _client.get('/settings');
    return WorkspaceSettings.fromJson(response.data as Map<String, dynamic>);
  }

  Future<WorkspaceSettings> updateSettings(Map<String, dynamic> changes) async {
    final response = await _client.put('/settings', body: changes);
    return WorkspaceSettings.fromJson(response.data as Map<String, dynamic>);
  }

  Future<AuditLogPageData> auditLogs({
    DateTime? from,
    DateTime? to,
    String? action,
    String? userId,
    String? role,
    int page = 1,
    int pageSize = 50,
  }) async {
    final response = await _client.get('/audit-logs', query: {
      if (userId != null) 'userId': userId,
      if (role != null) 'role': role,
      if (from != null) 'from': _date(from),
      if (to != null) 'to': _date(to),
      if (action != null && action.isNotEmpty) 'type': action,
      'page': page,
      'pageSize': pageSize,
    });
    return AuditLogPageData.fromJson(response.data as Map<String, dynamic>);
  }

  Future<String> statementCsv(String clientId) async {
    final response = await _client.get('/clients/$clientId/statement', query: {'format': 'csv'});
    return response.data.toString();
  }

  static String _date(DateTime value) =>
      '${value.year.toString().padLeft(4, '0')}-${value.month.toString().padLeft(2, '0')}-${value.day.toString().padLeft(2, '0')}';
}

final reportsApiProvider = Provider<ReportsApi>((ref) => ReportsApi(ref.watch(apiClientProvider)));

final dashboardProvider = FutureProvider<DashboardData>(
  (ref) => ref.watch(reportsApiProvider).dashboard(),
);

final workspaceSettingsProvider = FutureProvider<WorkspaceSettings>(
  (ref) => ref.watch(reportsApiProvider).settings(),
);

final auditLogsProvider = FutureProvider<AuditLogPageData>(
  (ref) => ref.watch(reportsApiProvider).auditLogs(),
);
