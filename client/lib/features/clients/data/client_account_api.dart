import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../../../core/money/money.dart';
import '../domain/client_account_models.dart';

/// HTTP access to API-25..29.
class ClientAccountApi {
  ClientAccountApi(this._client);

  final ApiClient _client;

  Future<ClientSummary> summary(String clientId) async {
    final response = await _client.get('/clients/$clientId/summary');
    return ClientSummary.fromJson(response.data as Map<String, dynamic>);
  }

  Future<LedgerPage> ledger(String clientId, {int page = 1, int pageSize = 50}) async {
    final response = await _client.get('/clients/$clientId/ledger', query: {'page': page, 'pageSize': pageSize});
    return LedgerPage.fromJson(response.data as Map<String, dynamic>);
  }

  Future<List<ClientScheduleItem>> schedule(String clientId) async {
    final response = await _client.get('/clients/$clientId/schedule');
    return (response.data as List<dynamic>)
        .map((e) => ClientScheduleItem.fromJson(e as Map<String, dynamic>))
        .toList(growable: false);
  }

  Future<ClientPayment> recordPayment(
    String clientId, {
    required Money amount,
    required DateTime date,
    required String method,
    String? note,
  }) async {
    final response = await _client.post('/clients/$clientId/payments', body: {
      'amount': amount.toApiString(),
      'date': date.toUtc().toIso8601String(),
      'method': method,
      'note': note,
    });
    return ClientPayment.fromJson(response.data as Map<String, dynamic>);
  }

  Future<void> adjustment(String clientId, {required String type, required Money amount, required String reason}) async {
    await _client.post('/clients/$clientId/adjustments', body: {
      'type': type,
      'amount': amount.toApiString(),
      'reason': reason,
    });
  }
}

final clientAccountApiProvider = Provider<ClientAccountApi>(
  (ref) => ClientAccountApi(ref.watch(apiClientProvider)),
);

final clientSummaryProvider = FutureProvider.family<ClientSummary, String>(
  (ref, clientId) => ref.watch(clientAccountApiProvider).summary(clientId),
);

final clientLedgerProvider = FutureProvider.family<LedgerPage, String>(
  (ref, clientId) => ref.watch(clientAccountApiProvider).ledger(clientId),
);

final clientScheduleProvider = FutureProvider.family<List<ClientScheduleItem>, String>(
  (ref, clientId) => ref.watch(clientAccountApiProvider).schedule(clientId),
);
