import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../auth/data/auth_api.dart';
import '../../auth/domain/auth_models.dart';
import '../../dashboard/data/reports_api.dart';
import '../../dashboard/domain/dashboard_models.dart';

/// Managers only: what each cashier did and when (sign-ins, new customers, sales, holds, cleared sales,
/// cash drawer, reprints). Filter by cashier, day range and action.
class CashierLogPage extends ConsumerStatefulWidget {
  const CashierLogPage({super.key});

  @override
  ConsumerState<CashierLogPage> createState() => _CashierLogPageState();
}

class _CashierLogPageState extends ConsumerState<CashierLogPage> {
  static const _actions = [
    'Login',
    'LoginFailed',
    'Logout',
    'CustomerCreated',
    'Sale',
    'SaleHeld',
    'SaleResumed',
    'SaleCleared',
    'DrawerOpened',
    'ReceiptReprinted',
  ];

  List<AppUser> _cashiers = const [];
  String? _cashierId;
  String? _action;
  DateTime _from = DateTime.now();
  DateTime _to = DateTime.now();
  int _page = 1;
  AuditLogPageData? _data;
  bool _loading = true;
  String? _error;

  @override
  void initState() {
    super.initState();
    _loadCashiers();
    _load();
  }

  Future<void> _loadCashiers() async {
    try {
      final members = await ref.read(authApiProvider).listMembers(status: 'Active');
      if (mounted) setState(() => _cashiers = members.where((m) => m.role == UserRole.cashier).toList());
    } on ApiException {
      // The log still works without the cashier filter.
    }
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final data = await ref.read(reportsApiProvider).auditLogs(
            from: _from,
            to: _to,
            action: _action,
            userId: _cashierId,
            role: _cashierId == null ? 'Cashier' : null,
            page: _page,
            pageSize: 100,
          );
      if (mounted) {
        setState(() {
          _data = data;
          _loading = false;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _loading = false;
          _error = error.message;
        });
      }
    }
  }

  Future<void> _pickDate({required bool from}) async {
    final picked = await showDatePicker(
      context: context,
      initialDate: from ? _from : _to,
      firstDate: DateTime(2020),
      lastDate: DateTime.now().add(const Duration(days: 1)),
    );
    if (picked == null) return;
    setState(() {
      if (from) {
        _from = picked;
        if (_to.isBefore(_from)) _to = _from;
      } else {
        _to = picked;
        if (_from.isAfter(_to)) _from = _to;
      }
      _page = 1;
    });
    _load();
  }

  String _label(AppLocalizations t, String action) => switch (action) {
        'Login' => t.logLogin,
        'LoginFailed' => t.logLoginFailed,
        'Logout' => t.logLogout,
        'CustomerCreated' => t.logCustomerCreated,
        'Sale' => t.logSale,
        'SaleHeld' => t.logSaleHeld,
        'SaleResumed' => t.logSaleResumed,
        'SaleCleared' => t.logSaleCleared,
        'DrawerOpened' => t.logDrawerOpened,
        'ReceiptReprinted' => t.logReceiptReprinted,
        _ => action,
      };

  /// Turns the stored JSON details into a short readable line (invoice number and total, customer...).
  static String _details(String? json) {
    if (json == null || json.isEmpty) return '';
    try {
      final map = jsonDecode(json);
      if (map is! Map<String, dynamic>) return json;
      final parts = <String>[
        for (final key in const ['number', 'total', 'paidNow', 'remaining', 'name', 'phone', 'details'])
          if (map[key] != null && '${map[key]}'.isNotEmpty) '${map[key]}',
      ];
      return parts.join('  ·  ');
    } on FormatException {
      return json;
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final data = _data;

    return Padding(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(t.cashierLog, style: theme.textTheme.headlineMedium),
          const SizedBox(height: AppSpacing.md),
          Wrap(
            spacing: AppSpacing.md,
            runSpacing: AppSpacing.sm,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              SizedBox(
                width: 240,
                child: DropdownButtonFormField<String?>(
                  initialValue: _cashierId,
                  isExpanded: true,
                  decoration: InputDecoration(labelText: t.roleCashier),
                  items: [
                    DropdownMenuItem(value: null, child: Text(t.allCashiers)),
                    for (final cashier in _cashiers) DropdownMenuItem(value: cashier.id, child: Text(cashier.fullName)),
                  ],
                  onChanged: (value) {
                    setState(() {
                      _cashierId = value;
                      _page = 1;
                    });
                    _load();
                  },
                ),
              ),
              SizedBox(
                width: 240,
                child: DropdownButtonFormField<String?>(
                  initialValue: _action,
                  isExpanded: true,
                  decoration: InputDecoration(labelText: t.action),
                  items: [
                    DropdownMenuItem(value: null, child: Text(t.allActions)),
                    for (final action in _actions) DropdownMenuItem(value: action, child: Text(_label(t, action))),
                  ],
                  onChanged: (value) {
                    setState(() {
                      _action = value;
                      _page = 1;
                    });
                    _load();
                  },
                ),
              ),
              OutlinedButton.icon(
                onPressed: () => _pickDate(from: true),
                icon: const Icon(Icons.event),
                label: Text('${t.fromDate}: ${formatDate(_from.toUtc(), locale: locale)}'),
              ),
              OutlinedButton.icon(
                onPressed: () => _pickDate(from: false),
                icon: const Icon(Icons.event),
                label: Text('${t.toDate}: ${formatDate(_to.toUtc(), locale: locale)}'),
              ),
              IconButton(onPressed: _load, icon: const Icon(Icons.refresh), tooltip: t.retry),
            ],
          ),
          const SizedBox(height: AppSpacing.md),
          Expanded(
            child: Card(
              child: _loading
                  ? const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton())
                  : _error != null
                      ? ErrorState(message: _error!, onRetry: _load, retryLabel: t.retry)
                      : (data == null || data.items.isEmpty)
                          ? EmptyState(message: t.noAuditEntries, icon: Icons.history)
                          : ListView.separated(
                              itemCount: data.items.length,
                              separatorBuilder: (_, __) => const Divider(height: 1),
                              itemBuilder: (context, index) {
                                final entry = data.items[index];
                                return ListTile(
                                  leading: SizedBox(
                                    width: 150,
                                    child: Text(formatDateTime(entry.createdAtUtc, locale: locale)),
                                  ),
                                  title: Text('${entry.userName ?? '—'}  ·  ${_label(t, entry.action)}'),
                                  subtitle: Text(_details(entry.detailsJson)),
                                );
                              },
                            ),
            ),
          ),
          if (data != null && data.totalCount > data.items.length)
            Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                IconButton(
                  onPressed: _page > 1
                      ? () {
                          setState(() => _page--);
                          _load();
                        }
                      : null,
                  icon: const Icon(Icons.chevron_left),
                ),
                Text('$_page'),
                IconButton(
                  onPressed: _page * 100 < data.totalCount
                      ? () {
                          setState(() => _page++);
                          _load();
                        }
                      : null,
                  icon: const Icon(Icons.chevron_right),
                ),
              ],
            ),
        ],
      ),
    );
  }
}
