import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/intl.dart';

import '../../../app/providers.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/money/money.dart';
import '../../../core/printing/document_archive.dart';
import '../../../core/printing/print_settings.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../../clients/data/client_account_api.dart';
import '../../clients/data/clients_api.dart';
import '../../clients/domain/client_models.dart';
import '../../stock/data/stock_api.dart';
import '../../stock/domain/stock_models.dart';
import '../data/sales_api.dart';
import '../domain/sale_models.dart';
import 'sale_receipt.dart';

/// S9 New Sale (FR-OUT-1..6): client, lines, discount/paid now and the payment plan panel.
class NewSalePage extends ConsumerStatefulWidget {
  const NewSalePage({super.key});

  @override
  ConsumerState<NewSalePage> createState() => _NewSalePageState();
}

class _DraftSaleLine {
  _DraftSaleLine(this.item, this.quantity, this.unitPrice);

  final StockItem item;
  final TextEditingController quantity;
  final TextEditingController unitPrice;

  Money get lineTotal {
    final qty = double.tryParse(quantity.text) ?? 0;
    final price = Money.parse(unitPrice.text.isEmpty ? '0' : unitPrice.text);
    return Money.fromMinorUnits((qty * price.minorUnits).round());
  }

  void dispose() {
    quantity.dispose();
    unitPrice.dispose();
  }
}

class _NewSalePageState extends ConsumerState<NewSalePage> {
  Client? _client;
  final _discount = TextEditingController(text: '0');
  final _paidNow = TextEditingController(text: '0');
  final _notes = TextEditingController();
  final List<_DraftSaleLine> _lines = [];
  String _method = 'Cash';
  String _planType = 'single';
  DateTime _firstDue = DateTime.now().add(const Duration(days: 30));
  final _installments = TextEditingController(text: '3');
  String _interval = 'monthly';
  bool _saving = false;
  String? _error;

  @override
  void dispose() {
    _discount.dispose();
    _paidNow.dispose();
    _notes.dispose();
    _installments.dispose();
    for (final line in _lines) {
      line.dispose();
    }
    super.dispose();
  }

  Money get _subtotal => _lines.fold(const Money.zero(), (sum, line) => sum + line.lineTotal);

  Money get _discountValue => Money.parse(_discount.text.isEmpty ? '0' : _discount.text);

  Money get _total {
    final total = _subtotal - _discountValue;
    return total.isNegative ? const Money.zero() : total;
  }

  Money get _paidNowValue => Money.parse(_paidNow.text.isEmpty ? '0' : _paidNow.text);

  Money get _remaining => _total - _paidNowValue;

  List<PlannedInstallment> get _preview {
    if (_remaining.minorUnits <= 0) {
      return const [];
    }

    if (_planType == 'single') {
      return [PlannedInstallment(1, _firstDue, _remaining)];
    }

    final count = int.tryParse(_installments.text) ?? 0;
    return PlannedInstallment.build(
      remaining: _remaining,
      count: count,
      firstDue: _firstDue,
      interval: _interval,
    );
  }

  Future<void> _pickClient() async {
    final client = await showDialog<Client>(context: context, builder: (_) => const _ClientPickerDialog());
    if (client != null) {
      setState(() => _client = client);
    }
  }

  Future<void> _addLine() async {
    final item = await showDialog<StockItem>(context: context, builder: (_) => const _SaleItemPickerDialog());
    if (item == null) {
      return;
    }

    setState(() {
      _lines.add(_DraftSaleLine(
        item,
        TextEditingController(text: '1'),
        TextEditingController(text: item.salePrice.toApiString()),
      ));
    });
  }

  Future<void> _save() async {
    if (_client == null) {
      setState(() => _error = AppLocalizations.of(context).chooseClient);
      return;
    }

    if (_lines.isEmpty) {
      setState(() => _error = AppLocalizations.of(context).addAtLeastOneLine);
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      Map<String, dynamic>? plan;
      if (_remaining.minorUnits > 0) {
        final due = DateFormat('yyyy-MM-dd').format(_firstDue);
        plan = _planType == 'single'
            ? {'type': 'single', 'firstDueDate': due}
            : {
                'type': 'installments',
                'firstDueDate': due,
                'count': int.tryParse(_installments.text) ?? 1,
                'interval': _interval,
              };
      }

      final sale = await ref.read(salesApiProvider).create(
            clientId: _client!.id,
            lines: _lines
                .map((line) => (
                      stockItemId: line.item.id,
                      quantity: line.quantity.text.trim(),
                      unitPrice: line.unitPrice.text.trim(),
                    ))
                .toList(growable: false),
            discount: _discountValue.toApiString(),
            paidNow: _paidNowValue.toApiString(),
            paymentMethod: _method,
            notes: _notes.text.trim().isEmpty ? null : _notes.text.trim(),
            plan: plan,
          );

      ref.invalidate(clientSummaryProvider(_client!.id));
      ref.invalidate(clientScheduleProvider(_client!.id));
      ref.invalidate(clientLedgerProvider(_client!.id));
      ref.invalidate(stockListProvider);

      if (!mounted) return;
      // Keep the invoice as Invoices<serial>.pdf.
      String? pdfNote;
      try {
        final path = await ref.read(documentArchiveProvider).save(
              saleReceipt(
                sale: sale,
                t: AppLocalizations.of(context),
                locale: contextLocale(context),
                language: ref.read(activeLanguageCodeProvider),
                settings: ref.read(printSettingsProvider),
                customerName: _client!.name,
                customerPhone: _client!.phone,
              ),
              sale.number,
            );
        pdfNote = path;
      } on Object catch (error) {
        pdfNote = 'PDF: $error';
      }

      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('${AppLocalizations.of(context).newSale}: ${sale.number}${pdfNote == null ? '' : '  ·  $pdfNote'}')),
      );

      setState(() {
        _saving = false;
        _lines.clear();
        _discount.text = '0';
        _paidNow.text = '0';
        _notes.clear();
      });
    } on ApiException catch (error) {
      setState(() {
        _saving = false;
        _error = error.code == 'STOCK_INSUFFICIENT'
            ? (error.details == null
                ? error.message
                : AppLocalizations.of(context).insufficientStock(
                    error.details!['itemName']?.toString() ?? '',
                    error.details!['itemCode']?.toString() ?? '',
                    error.details!['available']?.toString() ?? '',
                  ))
            : error.message;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final language = ref.watch(activeLanguageCodeProvider);

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(t.newSale, style: theme.textTheme.headlineMedium),
          const SizedBox(height: AppSpacing.lg),
          if (_error != null) ...[
            InlineErrorBanner(message: _error!),
            const SizedBox(height: AppSpacing.md),
          ],
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Row(
                children: [
                  Expanded(
                    child: _client == null
                        ? Text(t.chooseClient, style: theme.textTheme.bodyLarge)
                        : Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(_client!.name, style: theme.textTheme.titleLarge),
                              Text(_client!.phone, style: theme.textTheme.bodyMedium),
                            ],
                          ),
                  ),
                  OutlinedButton.icon(
                    onPressed: _pickClient,
                    icon: const Icon(Icons.person_search_outlined, size: 18),
                    label: Text(t.chooseClient),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.md),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Expanded(child: Text(t.addAtLeastOneLine, style: theme.textTheme.titleLarge)),
                      OutlinedButton.icon(
                        onPressed: _addLine,
                        icon: const Icon(Icons.add, size: 18),
                        label: Text(t.addLine),
                      ),
                    ],
                  ),
                  const SizedBox(height: AppSpacing.md),
                  if (_lines.isEmpty)
                    EmptyState(message: t.emptyState, icon: Icons.shopping_cart_outlined)
                  else
                    ..._lines.map((line) => _SaleLineRow(
                          line: line,
                          language: language,
                          locale: locale,
                          onRemove: () => setState(() {
                            _lines.remove(line);
                            line.dispose();
                          }),
                          onChanged: () => setState(() {}),
                        )),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.md),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Expanded(child: AppTextField(label: t.discount, controller: _discount, keyboardType: TextInputType.number)),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(child: AppTextField(label: t.paidNow, controller: _paidNow, keyboardType: TextInputType.number)),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(
                        child: DropdownButtonFormField<String>(
                          initialValue: _method,
                          decoration: InputDecoration(labelText: t.paymentMethod),
                          items: [
                            DropdownMenuItem(value: 'Cash', child: Text(t.cash)),
                            DropdownMenuItem(value: 'Transfer', child: Text(t.transfer)),
                            DropdownMenuItem(value: 'Other', child: Text(t.other)),
                          ],
                          onChanged: (value) => setState(() => _method = value ?? 'Cash'),
                        ),
                      ),
                      const SizedBox(width: AppSpacing.md),
                      Expanded(child: AppTextField(label: t.note, controller: _notes)),
                    ],
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.md),
          if (_remaining.minorUnits > 0)
            Card(
              child: Padding(
                padding: const EdgeInsets.all(AppSpacing.md),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text(t.paymentPlan, style: theme.textTheme.titleLarge),
                    const SizedBox(height: AppSpacing.md),
                    Row(
                      children: [
                        SegmentedButton<String>(
                          segments: [
                            ButtonSegment(value: 'single', label: Text(t.singleDueDate)),
                            ButtonSegment(value: 'installments', label: Text(t.installments)),
                          ],
                          selected: {_planType},
                          onSelectionChanged: (value) => setState(() => _planType = value.first),
                        ),
                        const SizedBox(width: AppSpacing.lg),
                        OutlinedButton.icon(
                          onPressed: () async {
                            final picked = await showDatePicker(
                              context: context,
                              initialDate: _firstDue,
                              firstDate: DateTime.now().subtract(const Duration(days: 1)),
                              lastDate: DateTime.now().add(const Duration(days: 3650)),
                            );
                            if (picked != null) setState(() => _firstDue = picked);
                          },
                          icon: const Icon(Icons.event_outlined, size: 18),
                          label: Text(formatDate(_firstDue.toUtc(), locale: locale)),
                        ),
                        if (_planType == 'installments') ...[
                          const SizedBox(width: AppSpacing.lg),
                          SizedBox(
                            width: 120,
                            child: AppTextField(label: t.numberOfInstallments, controller: _installments, keyboardType: TextInputType.number),
                          ),
                          const SizedBox(width: AppSpacing.md),
                          DropdownButton<String>(
                            value: _interval,
                            onChanged: (value) => setState(() => _interval = value ?? 'monthly'),
                            items: [
                              DropdownMenuItem(value: 'monthly', child: Text(t.monthly)),
                              DropdownMenuItem(value: 'weekly', child: Text(t.weekly)),
                            ],
                          ),
                        ],
                      ],
                    ),
                    const SizedBox(height: AppSpacing.md),
                    Text(t.preview, style: theme.textTheme.bodySmall),
                    const SizedBox(height: AppSpacing.sm),
                    ..._preview.map((installment) => Padding(
                          padding: const EdgeInsets.symmetric(vertical: 2),
                          child: Row(
                            children: [
                              SizedBox(width: 40, child: Text('${installment.number}')),
                              Expanded(child: Text(formatDate(installment.dueDate.toUtc(), locale: locale))),
                              Text(formatMoney(installment.amount, locale: locale, symbol: 'EGP')),
                            ],
                          ),
                        )),
                  ],
                ),
              ),
            ),
          const SizedBox(height: AppSpacing.md),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.md),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  _TotalRow(label: t.subtotal, value: _subtotal, locale: locale),
                  _TotalRow(label: t.discount, value: _discountValue, locale: locale),
                  _TotalRow(label: t.total, value: _total, locale: locale, bold: true),
                  _TotalRow(label: t.paidNow, value: _paidNowValue, locale: locale),
                  _TotalRow(
                    label: t.remaining,
                    value: _remaining,
                    locale: locale,
                    bold: true,
                    highlight: true,
                  ),
                  const SizedBox(height: AppSpacing.md),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.end,
                    children: [
                      TextButton(
                        onPressed: _saving ? null : () => setState(() {
                          for (final line in _lines) {
                            line.dispose();
                          }
                          _lines.clear();
                        }),
                        child: Text(t.cancel),
                      ),
                      const SizedBox(width: AppSpacing.sm),
                      PrimaryButton(label: t.save, loading: _saving, onPressed: _save),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _TotalRow extends StatelessWidget {
  const _TotalRow({
    required this.label,
    required this.value,
    required this.locale,
    this.bold = false,
    this.highlight = false,
  });

  final String label;
  final Money value;
  final String locale;
  final bool bold;
  final bool highlight;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 2),
      child: Row(
        children: [
          Expanded(child: Text(label, style: theme.textTheme.bodyLarge)),
          Text(
            formatMoney(value, locale: locale, symbol: 'EGP'),
            style: theme.textTheme.bodyLarge?.copyWith(
              fontWeight: bold ? FontWeight.w700 : FontWeight.w400,
              color: highlight ? AppColors.danger : null,
            ),
          ),
        ],
      ),
    );
  }
}

class _SaleLineRow extends StatelessWidget {
  const _SaleLineRow({
    required this.line,
    required this.language,
    required this.locale,
    required this.onRemove,
    required this.onChanged,
  });

  final _DraftSaleLine line;
  final String language;
  final String locale;
  final VoidCallback onRemove;
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);

    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.sm),
      child: Row(
        children: [
          Expanded(
            flex: 3,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(line.item.displayName(language)),
                Text('${t.itemCode}: ${line.item.code}', style: Theme.of(context).textTheme.labelSmall),
              ],
            ),
          ),
          Expanded(
            child: TextField(
              controller: line.quantity,
              keyboardType: TextInputType.number,
              decoration: InputDecoration(labelText: t.quantity),
              onChanged: (_) => onChanged(),
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: TextField(
              controller: line.unitPrice,
              keyboardType: TextInputType.number,
              decoration: InputDecoration(labelText: t.salePrice),
              onChanged: (_) => onChanged(),
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          SizedBox(
            width: 120,
            child: Text(
              formatMoney(line.lineTotal, locale: locale, symbol: 'EGP'),
              textAlign: TextAlign.end,
            ),
          ),
          IconButton(
            tooltip: t.removeLine,
            icon: const Icon(Icons.delete_outline, size: 18),
            onPressed: onRemove,
          ),
        ],
      ),
    );
  }
}

class _ClientPickerDialog extends ConsumerStatefulWidget {
  const _ClientPickerDialog();

  @override
  ConsumerState<_ClientPickerDialog> createState() => _ClientPickerDialogState();
}

class _ClientPickerDialogState extends ConsumerState<_ClientPickerDialog> {
  final _search = TextEditingController();
  List<Client> _results = const [];
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    _run('');
  }

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  Future<void> _run(String term) async {
    setState(() => _loading = true);
    final page = await ref.read(clientsApiProvider).list(search: term);
    if (!mounted) return;
    setState(() {
      _results = page.items;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);

    return AlertDialog(
      title: Text(t.chooseClient),
      content: SizedBox(
        width: 480,
        height: 400,
        child: Column(
          children: [
            TextField(
              controller: _search,
              autofocus: true,
              decoration: InputDecoration(hintText: t.searchClients, prefixIcon: const Icon(Icons.search)),
              onChanged: _run,
            ),
            const SizedBox(height: AppSpacing.md),
            Expanded(
              child: _loading
                  ? const LoadingSkeleton(rows: 4)
                  : ListView.builder(
                      itemCount: _results.length,
                      itemBuilder: (context, index) {
                        final client = _results[index];
                        return ListTile(
                          title: Text(client.name),
                          subtitle: Text(client.phone),
                          trailing: Text(formatMoney(client.balance, locale: contextLocale(context), symbol: 'EGP')),
                          onTap: () => Navigator.of(context).pop(client),
                        );
                      },
                    ),
            ),
          ],
        ),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(t.cancel)),
      ],
    );
  }
}

class _SaleItemPickerDialog extends ConsumerStatefulWidget {
  const _SaleItemPickerDialog();

  @override
  ConsumerState<_SaleItemPickerDialog> createState() => _SaleItemPickerDialogState();
}

class _SaleItemPickerDialogState extends ConsumerState<_SaleItemPickerDialog> {
  final _search = TextEditingController();
  List<StockItem> _results = const [];
  bool _loading = true;

  @override
  void initState() {
    super.initState();
    _run('');
  }

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  Future<void> _run(String term) async {
    setState(() => _loading = true);
    final page = await ref.read(stockApiProvider).listItems(search: term, pageSize: 20);
    if (!mounted) return;
    setState(() {
      _results = page.items.where((item) => !item.isArchived).toList(growable: false);
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final language = ref.watch(activeLanguageCodeProvider);

    return AlertDialog(
      title: Text(t.pickItem),
      content: SizedBox(
        width: 520,
        height: 420,
        child: Column(
          children: [
            TextField(
              controller: _search,
              autofocus: true,
              decoration: InputDecoration(hintText: t.search, prefixIcon: const Icon(Icons.search)),
              onChanged: _run,
              onSubmitted: (value) {
                if (_results.length == 1) {
                  Navigator.of(context).pop(_results.first);
                }
              },
            ),
            const SizedBox(height: AppSpacing.md),
            Expanded(
              child: _loading
                  ? const LoadingSkeleton(rows: 4)
                  : ListView.builder(
                      itemCount: _results.length,
                      itemBuilder: (context, index) {
                        final item = _results[index];
                        return ListTile(
                          title: Text(item.displayName(language)),
                          subtitle: Text('${item.code} · ${formatQuantity(item.quantityOnHand, locale: contextLocale(context))}'),
                          trailing: Text(formatMoney(item.salePrice, locale: contextLocale(context), symbol: 'EGP')),
                          onTap: () => Navigator.of(context).pop(item),
                        );
                      },
                    ),
            ),
          ],
        ),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(t.cancel)),
      ],
    );
  }
}
