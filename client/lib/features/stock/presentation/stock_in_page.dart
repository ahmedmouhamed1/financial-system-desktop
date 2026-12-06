import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/providers.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/money/money.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../data/stock_api.dart';
import '../domain/stock_models.dart';

/// S8 Stock In (FR-IN-1..5): header fields, an editable lines grid and a totals panel.
class StockInPage extends ConsumerStatefulWidget {
  const StockInPage({super.key});

  @override
  ConsumerState<StockInPage> createState() => _StockInPageState();
}

class _DraftLine {
  _DraftLine(this.item, this.quantity, this.unitCost);

  final StockItem item;
  final TextEditingController quantity;
  final TextEditingController unitCost;

  Money get total {
    final qty = double.tryParse(quantity.text) ?? 0;
    final cost = Money.parse(unitCost.text.isEmpty ? '0' : unitCost.text);
    return Money.fromMinorUnits((qty * cost.minorUnits).round());
  }

  void dispose() {
    quantity.dispose();
    unitCost.dispose();
  }
}

class _StockInPageState extends ConsumerState<StockInPage> {
  final _supplier = TextEditingController();
  final _notes = TextEditingController();
  final List<_DraftLine> _lines = [];
  bool _updatePurchasePrice = false;
  bool _saving = false;
  String? _error;

  @override
  void dispose() {
    _supplier.dispose();
    _notes.dispose();
    for (final line in _lines) {
      line.dispose();
    }
    super.dispose();
  }

  Future<void> _addLine() async {
    final item = await showDialog<StockItem>(
      context: context,
      builder: (_) => const _ItemPickerDialog(),
    );

    if (item == null) {
      return;
    }

    setState(() {
      _lines.add(_DraftLine(
        item,
        TextEditingController(text: '1'),
        TextEditingController(text: item.purchasePrice.toApiString()),
      ));
    });
  }

  Money get _totalCost =>
      _lines.fold(const Money.zero(), (sum, line) => sum + line.total);

  Future<void> _save() async {
    if (_lines.isEmpty) {
      setState(() => _error = AppLocalizations.of(context).addAtLeastOneLine);
      return;
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    try {
      final document = await ref.read(stockApiProvider).createStockIn(
            updatePurchasePrice: _updatePurchasePrice,
            supplierName: _supplier.text.trim().isEmpty ? null : _supplier.text.trim(),
            notes: _notes.text.trim().isEmpty ? null : _notes.text.trim(),
            lines: _lines
                .map((line) => (
                      stockItemId: line.item.id,
                      quantity: line.quantity.text.trim(),
                      unitCost: line.unitCost.text.trim().isEmpty ? null : line.unitCost.text.trim(),
                    ))
                .toList(growable: false),
          );

      ref.invalidate(stockListProvider);
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(content: Text('${AppLocalizations.of(context).stockIn} ${document.number}')),
      );
      setState(() {
        _saving = false;
        _lines.clear();
        _supplier.clear();
        _notes.clear();
      });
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
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final language = ref.watch(activeLanguageCodeProvider);

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(t.stockIn, style: theme.textTheme.headlineMedium),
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
                  Expanded(child: AppTextField(label: t.supplier, controller: _supplier)),
                  const SizedBox(width: AppSpacing.md),
                  Expanded(child: AppTextField(label: t.note, controller: _notes)),
                  const SizedBox(width: AppSpacing.md),
                  CheckboxListTile(
                    value: _updatePurchasePrice,
                    onChanged: (value) => setState(() => _updatePurchasePrice = value ?? false),
                    title: Text(t.updatePurchasePrice),
                    controlAffinity: ListTileControlAffinity.leading,
                    contentPadding: EdgeInsets.zero,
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
                    EmptyState(message: t.emptyState, icon: Icons.playlist_add)
                  else
                    ..._lines.map((line) => _LineRow(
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
              child: Row(
                children: [
                  Expanded(
                    child: Text(
                      '${t.totalCost}: ${formatMoney(_totalCost, locale: locale, symbol: 'EGP')}',
                      style: theme.textTheme.titleLarge,
                    ),
                  ),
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
            ),
          ),
        ],
      ),
    );
  }
}

class _LineRow extends StatelessWidget {
  const _LineRow({
    required this.line,
    required this.language,
    required this.locale,
    required this.onRemove,
    required this.onChanged,
  });

  final _DraftLine line;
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
              controller: line.unitCost,
              keyboardType: TextInputType.number,
              decoration: InputDecoration(labelText: t.purchasePrice),
              onChanged: (_) => onChanged(),
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          SizedBox(
            width: 120,
            child: Text(
              formatMoney(line.total, locale: locale, symbol: 'EGP'),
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

/// FR-IN-3: search by name or code; typing a code and pressing Enter adds it directly.
class _ItemPickerDialog extends ConsumerStatefulWidget {
  const _ItemPickerDialog();

  @override
  ConsumerState<_ItemPickerDialog> createState() => _ItemPickerDialogState();
}

class _ItemPickerDialogState extends ConsumerState<_ItemPickerDialog> {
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
              onChanged: (value) => _run(value),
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
                          title: Text(item.displayName(ref.watch(activeLanguageCodeProvider))),
                          subtitle: Text('${item.code} · ${formatQuantity(item.quantityOnHand, locale: 'en')}'),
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
