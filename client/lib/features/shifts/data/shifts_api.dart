import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/api_client.dart';
import '../../../core/money/money.dart';

/// A till shift with its income split by payment method (selling amounts only, never cost).
class ShiftInfo {
  const ShiftInfo({
    required this.id,
    required this.number,
    required this.userName,
    required this.openedAtUtc,
    required this.closedAtUtc,
    required this.isOpen,
    required this.openingCash,
    required this.salesCount,
    required this.cashTotal,
    required this.transferTotal,
    required this.otherTotal,
    required this.totalIncome,
    required this.expectedCash,
    required this.countedCash,
    required this.cashDifference,
  });

  factory ShiftInfo.fromJson(Map<String, dynamic> json) {
    Money money(String key) => Money.parse(json[key]?.toString() ?? '0');
    Money? optional(String key) => json[key] == null ? null : Money.parse(json[key].toString());
    return ShiftInfo(
      id: json['id'] as String,
      number: json['number'] as String? ?? '',
      userName: json['userName'] as String? ?? '',
      openedAtUtc: DateTime.tryParse(json['openedAtUtc'] as String? ?? '') ?? DateTime.now().toUtc(),
      closedAtUtc: json['closedAtUtc'] == null ? null : DateTime.tryParse(json['closedAtUtc'] as String),
      isOpen: json['isOpen'] as bool? ?? false,
      openingCash: money('openingCash'),
      salesCount: json['salesCount'] as int? ?? 0,
      cashTotal: money('cashTotal'),
      transferTotal: money('transferTotal'),
      otherTotal: money('otherTotal'),
      totalIncome: money('totalIncome'),
      expectedCash: money('expectedCash'),
      countedCash: optional('countedCash'),
      cashDifference: optional('cashDifference'),
    );
  }

  final String id;
  final String number;
  final String userName;
  final DateTime openedAtUtc;
  final DateTime? closedAtUtc;
  final bool isOpen;
  final Money openingCash;
  final int salesCount;
  final Money cashTotal;
  final Money transferTotal;
  final Money otherTotal;
  final Money totalIncome;
  final Money expectedCash;
  final Money? countedCash;
  final Money? cashDifference;
}

class ShiftsApi {
  ShiftsApi(this._client);

  final ApiClient _client;

  /// The signed-in user's open shift, or null.
  Future<ShiftInfo?> current() async {
    final response = await _client.get('/shifts/current');
    if (response.statusCode == 204 || response.data == null || response.data is! Map) return null;
    return ShiftInfo.fromJson(response.data as Map<String, dynamic>);
  }

  Future<ShiftInfo> open(Money openingCash) async {
    final response = await _client.post('/shifts/open', body: {'openingCash': openingCash.toApiString()});
    return ShiftInfo.fromJson(response.data as Map<String, dynamic>);
  }

  Future<ShiftInfo> close(Money countedCash, {String? notes}) async {
    final response = await _client.post('/shifts/current/close', body: {
      'countedCash': countedCash.toApiString(),
      'notes': notes,
    });
    return ShiftInfo.fromJson(response.data as Map<String, dynamic>);
  }

  /// Managers: all shifts, newest first.
  Future<List<ShiftInfo>> list({String? userId, DateTime? from, DateTime? to}) async {
    String date(DateTime d) =>
        '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
    final response = await _client.get('/shifts', query: {
      if (userId != null) 'userId': userId,
      if (from != null) 'from': date(from),
      if (to != null) 'to': date(to),
      'pageSize': 100,
    });
    return ((response.data as Map<String, dynamic>)['items'] as List<dynamic>)
        .map((e) => ShiftInfo.fromJson(e as Map<String, dynamic>))
        .toList(growable: false);
  }
}

final shiftsApiProvider = Provider<ShiftsApi>((ref) => ShiftsApi(ref.watch(apiClientProvider)));
