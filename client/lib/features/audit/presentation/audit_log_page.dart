import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../dashboard/data/reports_api.dart';
import '../../dashboard/domain/dashboard_models.dart';

/// S15 Audit Log (FR-AUD): filters by type and date plus the newest entries first.
class AuditLogPage extends ConsumerStatefulWidget {
  const AuditLogPage({super.key});

  @override
  ConsumerState<AuditLogPage> createState() => _AuditLogPageState();
}

class _AuditLogPageState extends ConsumerState<AuditLogPage> {
  AuditLogPageData? _page;
  bool _loading = true;
  String? _error;
  String? _action;
  DateTime? _from;
  DateTime? _to;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });

    try {
      final page = await ref.read(reportsApiProvider).auditLogs(from: _from, to: _to, action: _action);
      if (!mounted) return;
      setState(() {
        _page = page;
        _loading = false;
      });
    } on ApiException catch (error) {
      if (!mounted) return;
      setState(() {
        _loading = false;
        _error = error.message;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Padding(
          padding: const EdgeInsets.all(AppSpacing.lg),
          child: Row(
            children: [
              Expanded(child: Text(t.auditLog, style: theme.textTheme.headlineMedium)),
              DropdownButton<String?>(
                value: _action,
                hint: Text(t.actionType),
                items: [
                  DropdownMenuItem(value: null, child: Text(t.allActions)),
                  ...auditActions.map((action) => DropdownMenuItem(value: action, child: Text(action))),
                ],
                onChanged: (value) {
                  setState(() => _action = value);
                  _load();
                },
              ),
              const SizedBox(width: AppSpacing.md),
              OutlinedButton.icon(
                onPressed: () async {
                  final picked = await showDatePicker(
                    context: context,
                    initialDate: _from ?? DateTime.now(),
                    firstDate: DateTime.now().subtract(const Duration(days: 3650)),
                    lastDate: DateTime.now(),
                  );
                  if (picked != null) {
                    setState(() => _from = picked);
                    _load();
                  }
                },
                icon: const Icon(Icons.event_outlined, size: 18),
                label: Text(_from == null ? t.fromDate : formatDate(_from!.toUtc(), locale: locale)),
              ),
              const SizedBox(width: AppSpacing.sm),
              OutlinedButton.icon(
                onPressed: () async {
                  final picked = await showDatePicker(
                    context: context,
                    initialDate: _to ?? DateTime.now(),
                    firstDate: DateTime.now().subtract(const Duration(days: 3650)),
                    lastDate: DateTime.now(),
                  );
                  if (picked != null) {
                    setState(() => _to = picked);
                    _load();
                  }
                },
                icon: const Icon(Icons.event_available_outlined, size: 18),
                label: Text(_to == null ? t.toDate : formatDate(_to!.toUtc(), locale: locale)),
              ),
              const SizedBox(width: AppSpacing.sm),
              IconButton(
                tooltip: t.retry,
                icon: const Icon(Icons.refresh),
                onPressed: _load,
              ),
            ],
          ),
        ),
        Expanded(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(AppSpacing.lg, 0, AppSpacing.lg, AppSpacing.lg),
            child: _error != null
                ? ErrorState(message: _error!, onRetry: _load, retryLabel: t.retry)
                : _loading
                    ? const LoadingSkeleton()
                    : (_page?.items.isEmpty ?? true)
                        ? EmptyState(message: t.noAuditEntries, icon: Icons.history)
                        : Card(
                            child: DataTable2(
                              columnSpacing: AppSpacing.md,
                              horizontalMargin: AppSpacing.md,
                              minWidth: 900,
                              columns: [
                                DataColumn2(label: Text(t.date), size: ColumnSize.S),
                                DataColumn2(label: Text(t.user), size: ColumnSize.M),
                                DataColumn2(label: Text(t.actionType), size: ColumnSize.S),
                                DataColumn2(label: Text(t.entity), size: ColumnSize.M),
                                DataColumn2(label: Text(t.details), size: ColumnSize.L),
                              ],
                              rows: (_page?.items ?? const [])
                                  .map((entry) => DataRow2(cells: [
                                        DataCell(Text(formatDateTime(entry.createdAtUtc, locale: locale))),
                                        DataCell(Text(entry.userName ?? '—')),
                                        DataCell(Text(entry.action)),
                                        DataCell(Text(entry.entityType)),
                                        DataCell(Text(entry.detailsJson ?? '')),
                                      ]))
                                  .toList(growable: false),
                            ),
                          ),
          ),
        ),
      ],
    );
  }
}
