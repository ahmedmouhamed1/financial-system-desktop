import 'package:data_table_2/data_table_2.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../data/clients_api.dart';
import '../domain/client_models.dart';

/// S10 Clients List (FR-CLI-2): search, balance/overdue chips and the client table.
class ClientsPage extends ConsumerStatefulWidget {
  const ClientsPage({super.key});

  @override
  ConsumerState<ClientsPage> createState() => _ClientsPageState();
}

class _ClientsPageState extends ConsumerState<ClientsPage> {
  final _search = TextEditingController();

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final filters = ref.watch(clientFiltersProvider);
    final page = ref.watch(clientListProvider);

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(child: Text(t.clients, style: theme.textTheme.headlineMedium)),
              PrimaryButton(
                label: t.addClient,
                icon: Icons.person_add_alt,
                onPressed: () => showDialog<void>(
                  context: context,
                  builder: (_) => const ClientDialog(),
                ),
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.md),
          Row(
            children: [
              Expanded(
                child: TextField(
                  controller: _search,
                  decoration: InputDecoration(hintText: t.searchClients, prefixIcon: const Icon(Icons.search)),
                  onSubmitted: (value) =>
                      ref.read(clientFiltersProvider.notifier).state = filters.copyWith(search: value),
                ),
              ),
              const SizedBox(width: AppSpacing.md),
              FilterChip(
                label: Text(t.withBalance),
                selected: filters.hasBalance,
                onSelected: (value) =>
                    ref.read(clientFiltersProvider.notifier).state = filters.copyWith(hasBalance: value),
              ),
              const SizedBox(width: AppSpacing.sm),
              FilterChip(
                label: Text(t.overdue),
                selected: filters.overdue,
                onSelected: (value) =>
                    ref.read(clientFiltersProvider.notifier).state = filters.copyWith(overdue: value),
              ),
            ],
          ),
          const SizedBox(height: AppSpacing.lg),
          page.when(
            loading: () => const LoadingSkeleton(),
            error: (error, _) => ErrorState(
              message: error is ApiException ? error.message : error.toString(),
              onRetry: () => ref.invalidate(clientListProvider),
              retryLabel: t.retry,
            ),
            data: (data) => data.items.isEmpty
                ? EmptyState(message: t.noClients, icon: Icons.people_outline)
                : Card(
                    child: SizedBox(
                      height: 52.0 * (data.items.length + 1),
                      child: DataTable2(
                        columnSpacing: AppSpacing.md,
                        horizontalMargin: AppSpacing.md,
                        minWidth: 900,
                        columns: [
                          DataColumn2(label: Text(t.clientName), size: ColumnSize.L),
                          DataColumn2(label: Text(t.clientPhone), size: ColumnSize.M),
                          DataColumn2(label: Text(t.totalPurchases), numeric: true, size: ColumnSize.S),
                          DataColumn2(label: Text(t.remaining), numeric: true, size: ColumnSize.S),
                          DataColumn2(label: Text(t.nextDue), size: ColumnSize.S),
                          DataColumn2(label: Text(t.status), size: ColumnSize.S),
                        ],
                        rows: data.items.map((client) {
                          return DataRow2(
                            onTap: () => context.go('${AppRoutes.clients}/${client.id}'),
                            cells: [
                              DataCell(Text(client.name)),
                              DataCell(Text(client.phone)),
                              DataCell(Text(formatMoney(client.totalPurchases, locale: locale, symbol: 'EGP'))),
                              DataCell(Text(
                                formatMoney(client.balance, locale: locale, symbol: 'EGP'),
                                style: TextStyle(
                                  color: client.balance.isNegative ? AppColors.success : null,
                                  fontWeight: FontWeight.w600,
                                ),
                              )),
                              DataCell(Text(
                                client.nextDueDate == null ? '—' : formatDate(client.nextDueDate!, locale: locale),
                              )),
                              DataCell(
                                client.hasOverdue
                                    ? StatusChip(label: t.overdue, color: AppColors.danger)
                                    : client.balance.isNegative
                                        ? StatusChip(label: t.credit, color: AppColors.success)
                                        : const SizedBox.shrink(),
                              ),
                            ],
                          );
                        }).toList(growable: false),
                      ),
                    ),
                  ),
          ),
        ],
      ),
    );
  }
}

/// Create/edit dialog for FR-CLI-1. Phone is required and normalized by the server (BR-9).
class ClientDialog extends ConsumerStatefulWidget {
  const ClientDialog({super.key, this.existing});

  final Client? existing;

  @override
  ConsumerState<ClientDialog> createState() => _ClientDialogState();
}

class _ClientDialogState extends ConsumerState<ClientDialog> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _name;
  late final TextEditingController _phone;
  late final TextEditingController _phone2;
  late final TextEditingController _address;
  late final TextEditingController _notes;
  bool _saving = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    final existing = widget.existing;
    _name = TextEditingController(text: existing?.name ?? '');
    _phone = TextEditingController(text: existing?.phone ?? '');
    _phone2 = TextEditingController(text: existing?.phone2 ?? '');
    _address = TextEditingController(text: existing?.address ?? '');
    _notes = TextEditingController(text: existing?.notes ?? '');
  }

  @override
  void dispose() {
    _name.dispose();
    _phone.dispose();
    _phone2.dispose();
    _address.dispose();
    _notes.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!(_formKey.currentState?.validate() ?? false)) {
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      final api = ref.read(clientsApiProvider);
      if (widget.existing == null) {
        await api.create(
          name: _name.text.trim(),
          phone: _phone.text.trim(),
          phone2: _phone2.text.trim(),
          address: _address.text.trim(),
          notes: _notes.text.trim(),
        );
      } else {
        await api.update(
          widget.existing!.id,
          name: _name.text.trim(),
          phone: _phone.text.trim(),
          phone2: _phone2.text.trim(),
          address: _address.text.trim(),
          notes: _notes.text.trim(),
        );
      }

      ref.invalidate(clientListProvider);
      if (mounted) Navigator.of(context).pop();
    } on ApiException catch (error) {
      setState(() {
        _saving = false;
        _error = error.message;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);

    return AlertDialog(
      title: Text(widget.existing == null ? t.addClient : t.editClient),
      content: SizedBox(
        width: 520,
        child: Form(
          key: _formKey,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                if (_error != null) ...[
                  InlineErrorBanner(message: _error!),
                  const SizedBox(height: AppSpacing.md),
                ],
                AppTextField(
                  label: t.clientName,
                  controller: _name,
                  autofocus: true,
                  validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                ),
                const SizedBox(height: AppSpacing.md),
                AppTextField(
                  label: t.clientPhone,
                  controller: _phone,
                  keyboardType: TextInputType.phone,
                  validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                ),
                const SizedBox(height: AppSpacing.md),
                AppTextField(label: t.secondPhone, controller: _phone2, keyboardType: TextInputType.phone),
                const SizedBox(height: AppSpacing.md),
                AppTextField(label: t.address, controller: _address),
                const SizedBox(height: AppSpacing.md),
                AppTextField(label: t.note, controller: _notes),
              ],
            ),
          ),
        ),
      ),
      actions: [
        TextButton(onPressed: _saving ? null : () => Navigator.of(context).pop(), child: Text(t.cancel)),
        FilledButton(
          onPressed: _saving ? null : _save,
          child: _saving
              ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
              : Text(t.save),
        ),
      ],
    );
  }
}
