import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../sales/data/sales_api.dart';
import '../data/client_account_api.dart';
import '../domain/client_account_models.dart';
import 'record_payment_dialog.dart';

/// S11 Client Profile (FR-CLI-3): header with balance, four tabs and the record-payment action.
class ClientProfilePage extends ConsumerWidget {
  const ClientProfilePage({super.key, required this.clientId});

  final String clientId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final summary = ref.watch(clientSummaryProvider(clientId));

    return summary.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error is ApiException ? error.message : error.toString(),
        onRetry: () => ref.invalidate(clientSummaryProvider(clientId)),
        retryLabel: t.retry,
      ),
      data: (data) => DefaultTabController(
        length: 4,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Row(
                children: [
                  CircleAvatar(
                    radius: 26,
                    child: Text(data.name.isEmpty ? '?' : data.name.substring(0, 1).toUpperCase()),
                  ),
                  const SizedBox(width: AppSpacing.md),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(data.name, style: Theme.of(context).textTheme.headlineMedium),
                        Text(data.phone, style: Theme.of(context).textTheme.bodyMedium),
                      ],
                    ),
                  ),
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      Text(
                        formatMoney(data.balance, locale: contextLocale(context), symbol: 'EGP'),
                        style: Theme.of(context).textTheme.headlineMedium?.copyWith(
                              color: data.isCredit ? AppColors.success : AppColors.danger,
                            ),
                      ),
                      Text(t.remaining, style: Theme.of(context).textTheme.labelSmall),
                    ],
                  ),
                  const SizedBox(width: AppSpacing.lg),
                  PrimaryButton(
                    label: t.recordPayment,
                    icon: Icons.payments_outlined,
                    onPressed: () => showDialog<void>(
                      context: context,
                      builder: (_) => RecordPaymentDialog(clientId: clientId, clientName: data.name),
                    ),
                  ),
                ],
              ),
            ),
            TabBar(
              tabs: [
                Tab(text: t.summary, height: 48),
                Tab(text: t.ledger, height: 48),
                Tab(text: t.paymentPlan, height: 48),
                Tab(text: t.purchases, height: 48),
              ],
            ),
            Expanded(
              child: TabBarView(
                children: [
                  _SummaryTab(clientId: clientId, summary: data),
                  _LedgerTab(clientId: clientId),
                  _ScheduleTab(clientId: clientId),
                  _PurchasesTab(clientId: clientId),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _SummaryTab extends ConsumerWidget {
  const _SummaryTab({required this.clientId, required this.summary});

  final String clientId;
  final ClientSummary summary;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final locale = contextLocale(context);
    final schedule = ref.watch(clientScheduleProvider(clientId));

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              _KpiCard(label: t.totalPurchases, value: formatMoney(summary.totalPurchases, locale: locale, symbol: 'EGP')),
              _KpiCard(label: t.paid, value: formatMoney(summary.totalPaid, locale: locale, symbol: 'EGP')),
              _KpiCard(
                label: t.remaining,
                value: formatMoney(summary.balance, locale: locale, symbol: 'EGP'),
                accent: summary.isCredit ? AppColors.success : AppColors.danger,
              ),
              _KpiCard(
                label: t.overdue,
                value: formatMoney(summary.overdueAmount, locale: locale, symbol: 'EGP'),
                accent: summary.hasOverdue ? AppColors.danger : null,
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.lg),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(t.nextDue, style: Theme.of(context).textTheme.titleLarge),
                  const SizedBox(height: AppSpacing.sm),
                  Text(
                    summary.nextDueDate == null
                        ? t.emptyState
                        : '${formatDate(summary.nextDueDate!.toUtc(), locale: locale)} · '
                            '${formatMoney(summary.nextDueAmount, locale: locale, symbol: 'EGP')}',
                    style: Theme.of(context).textTheme.bodyLarge,
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          schedule.when(
            loading: () => const LoadingSkeleton(rows: 2),
            error: (error, _) => Text(error.toString()),
            data: (items) {
              final upcoming = items.where((item) => item.status != 'Paid').take(3).toList(growable: false);
              return Card(
                child: Padding(
                  padding: const EdgeInsets.all(AppSpacing.md),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(t.paymentPlan, style: Theme.of(context).textTheme.titleLarge),
                      const SizedBox(height: AppSpacing.sm),
                      if (upcoming.isEmpty)
                        Text(t.emptyState)
                      else
                        ...upcoming.map((item) => Padding(
                              padding: const EdgeInsets.symmetric(vertical: 4),
                              child: Row(
                                children: [
                                  Expanded(child: Text(formatDate(item.dueDate.toUtc(), locale: locale))),
                                  Text(formatMoney(item.outstanding, locale: locale, symbol: 'EGP')),
                                  const SizedBox(width: AppSpacing.md),
                                  StatusChip(label: _statusLabel(t, item.status), color: _statusColor(item.status)),
                                ],
                              ),
                            )),
                    ],
                  ),
                ),
              );
            },
          ),
        ],
      ),
    );
  }
}

class _KpiCard extends StatelessWidget {
  const _KpiCard({required this.label, required this.value, this.accent});

  final String label;
  final String value;
  final Color? accent;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Expanded(
      child: Card(
        margin: const EdgeInsets.only(right: AppSpacing.md),
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.md),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label, style: theme.textTheme.labelSmall),
              const SizedBox(height: AppSpacing.sm),
              Text(
                value,
                style: theme.textTheme.titleLarge?.copyWith(color: accent, fontWeight: FontWeight.w700),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _LedgerTab extends ConsumerWidget {
  const _LedgerTab({required this.clientId});

  final String clientId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final locale = contextLocale(context);
    final ledger = ref.watch(clientLedgerProvider(clientId));

    return ledger.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error.toString(),
        onRetry: () => ref.invalidate(clientLedgerProvider(clientId)),
        retryLabel: t.retry,
      ),
      data: (page) => page.items.isEmpty
          ? EmptyState(message: t.emptyState, icon: Icons.receipt_long_outlined)
          : Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Card(
                child: SizedBox(
                  height: 52.0 * (page.items.length + 1).clamp(2, 12),
                  child: DataTable2(
                    columnSpacing: AppSpacing.md,
                    horizontalMargin: AppSpacing.md,
                    minWidth: 1000,
                    columns: [
                      DataColumn2(label: Text(t.date), size: ColumnSize.S),
                      DataColumn2(label: Text(t.status), size: ColumnSize.S),
                      DataColumn2(label: Text(t.reference), size: ColumnSize.S),
                      DataColumn2(label: Text(t.itemName), size: ColumnSize.L),
                      DataColumn2(label: Text(t.debit), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.credit), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.remaining), numeric: true, size: ColumnSize.S),
                    ],
                    rows: page.items
                        .map((entry) => DataRow2(cells: [
                              DataCell(Text(formatDate(entry.dateUtc, locale: locale))),
                              DataCell(Text(entry.type)),
                              DataCell(Text(entry.referenceNumber ?? '—')),
                              DataCell(Text(entry.items.join(', '))),
                              DataCell(Text(entry.debit.isZero ? '—' : formatMoney(entry.debit, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(entry.credit.isZero ? '—' : formatMoney(entry.credit, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(entry.balanceAfter, locale: locale, symbol: 'EGP'))),
                            ]))
                        .toList(growable: false),
                  ),
                ),
              ),
            ),
    );
  }
}

class _ScheduleTab extends ConsumerWidget {
  const _ScheduleTab({required this.clientId});

  final String clientId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final locale = contextLocale(context);
    final schedule = ref.watch(clientScheduleProvider(clientId));

    return schedule.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error.toString(),
        onRetry: () => ref.invalidate(clientScheduleProvider(clientId)),
        retryLabel: t.retry,
      ),
      data: (items) => items.isEmpty
          ? EmptyState(message: t.emptyState, icon: Icons.event_available_outlined)
          : Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Card(
                child: SizedBox(
                  height: 52.0 * (items.length + 1).clamp(2, 12),
                  child: DataTable2(
                    columnSpacing: AppSpacing.md,
                    horizontalMargin: AppSpacing.md,
                    minWidth: 800,
                    columns: [
                      DataColumn2(label: Text(t.installment), size: ColumnSize.S),
                      DataColumn2(label: Text(t.dueDate), size: ColumnSize.M),
                      DataColumn2(label: Text(t.amount), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.paid), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.remaining), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.status), size: ColumnSize.S),
                    ],
                    rows: items
                        .map((item) => DataRow2(cells: [
                              DataCell(Text('${item.installmentNo}')),
                              DataCell(Text(formatDate(item.dueDate.toUtc(), locale: locale))),
                              DataCell(Text(formatMoney(item.amount, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(item.paidAmount, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(item.outstanding, locale: locale, symbol: 'EGP'))),
                              DataCell(StatusChip(label: _statusLabel(t, item.status), color: _statusColor(item.status))),
                            ]))
                        .toList(growable: false),
                  ),
                ),
              ),
            ),
    );
  }
}

class _PurchasesTab extends ConsumerWidget {
  const _PurchasesTab({required this.clientId});

  final String clientId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final t = AppLocalizations.of(context);
    final locale = contextLocale(context);
    final sales = ref.watch(clientSalesProvider(clientId));

    return sales.when(
      loading: () => const Padding(padding: EdgeInsets.all(AppSpacing.lg), child: LoadingSkeleton()),
      error: (error, _) => ErrorState(
        message: error.toString(),
        onRetry: () => ref.invalidate(clientSalesProvider(clientId)),
        retryLabel: t.retry,
      ),
      data: (page) => page.items.isEmpty
          ? EmptyState(message: t.emptyState, icon: Icons.shopping_bag_outlined)
          : Padding(
              padding: const EdgeInsets.all(AppSpacing.lg),
              child: Card(
                child: SizedBox(
                  height: 52.0 * (page.items.length + 1).clamp(2, 12),
                  child: DataTable2(
                    columnSpacing: AppSpacing.md,
                    horizontalMargin: AppSpacing.md,
                    minWidth: 800,
                    columns: [
                      DataColumn2(label: Text(t.reference), size: ColumnSize.S),
                      DataColumn2(label: Text(t.date), size: ColumnSize.S),
                      DataColumn2(label: Text(t.total), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.paid), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.remaining), numeric: true, size: ColumnSize.S),
                      DataColumn2(label: Text(t.status), size: ColumnSize.S),
                    ],
                    rows: page.items
                        .map((sale) => DataRow2(cells: [
                              DataCell(Text(sale.number)),
                              DataCell(Text(formatDate(sale.dateUtc, locale: locale))),
                              DataCell(Text(formatMoney(sale.total, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(sale.paidNow, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(formatMoney(sale.remaining, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(sale.status)),
                            ]))
                        .toList(growable: false),
                  ),
                ),
              ),
            ),
    );
  }
}

String _statusLabel(AppLocalizations t, String status) => switch (status.toLowerCase()) {
      'paid' => t.paid,
      'partial' => t.partial,
      'overdue' => t.overdue,
      'duetoday' => t.today,
      _ => t.upcoming,
    };

Color _statusColor(String status) => switch (status.toLowerCase()) {
      'paid' => AppColors.success,
      'partial' => AppColors.warning,
      'overdue' => AppColors.danger,
      _ => AppColors.primary,
    };
