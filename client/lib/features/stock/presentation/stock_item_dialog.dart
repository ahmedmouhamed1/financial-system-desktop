import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';
import '../data/stock_api.dart';

/// S6 Stock Item Form (FR-STK-1) as a dialog: create or edit an item.
class StockItemDialog extends ConsumerStatefulWidget {
  const StockItemDialog({super.key, this.existing});

  /// When set the dialog edits the item; otherwise it creates a new one.
  final Map<String, dynamic>? existing;

  @override
  ConsumerState<StockItemDialog> createState() => _StockItemDialogState();
}

class _StockItemDialogState extends ConsumerState<StockItemDialog> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _code;
  late final TextEditingController _barcode;
  late final TextEditingController _nameEn;
  late final TextEditingController _nameAr;
  late final TextEditingController _purchase;
  late final TextEditingController _sale;
  late final TextEditingController _threshold;
  late final TextEditingController _category;
  String _unit = 'piece';
  bool _saving = false;
  String? _error;

  bool get _isEdit => widget.existing != null;

  @override
  void initState() {
    super.initState();
    final existing = widget.existing;
    _code = TextEditingController(text: existing?['code']?.toString() ?? '');
    _barcode = TextEditingController(text: existing?['barcode']?.toString() ?? '');
    _nameEn = TextEditingController(text: existing?['nameEn']?.toString() ?? '');
    _nameAr = TextEditingController(text: existing?['nameAr']?.toString() ?? '');
    _purchase = TextEditingController(text: existing?['purchasePrice']?.toString() ?? '0.00');
    _sale = TextEditingController(text: existing?['salePrice']?.toString() ?? '0.00');
    _threshold = TextEditingController(text: existing?['lowStockThreshold']?.toString() ?? '5');
    _category = TextEditingController(text: existing?['category']?.toString() ?? '');
    _unit = existing?['unit']?.toString() ?? 'piece';
  }

  @override
  void dispose() {
    _code.dispose();
    _barcode.dispose();
    _nameEn.dispose();
    _nameAr.dispose();
    _purchase.dispose();
    _sale.dispose();
    _threshold.dispose();
    _category.dispose();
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
      final api = ref.read(stockApiProvider);
      if (_isEdit) {
        await api.updateItem(widget.existing!['id'] as String, {
          'code': _code.text.trim(),
          // An empty string clears the barcode on the server.
          'barcode': _barcode.text.trim(),
          'nameEn': _nameEn.text.trim(),
          'nameAr': _nameAr.text.trim(),
          'unit': _unit,
          'purchasePrice': _purchase.text.trim(),
          'salePrice': _sale.text.trim(),
          'lowStockThreshold': _threshold.text.trim(),
          'category': _category.text.trim(),
          // BR-10: the version the form was opened with; a mismatch returns 409.
          'expectedVersion': widget.existing!['version'],
        });
      } else {
        await api.createItem(
          code: _code.text.trim(),
          barcode: _barcode.text.trim().isEmpty ? null : _barcode.text.trim(),
          nameEn: _nameEn.text.trim(),
          nameAr: _nameAr.text.trim(),
          unit: _unit,
          purchasePrice: _purchase.text.trim(),
          salePrice: _sale.text.trim(),
          lowStockThreshold: _threshold.text.trim(),
          category: _category.text.trim(),
        );
      }

      ref.invalidate(stockListProvider);
      if (mounted) Navigator.of(context).pop();
    } on ApiException catch (error) {
      setState(() {
        _saving = false;
        _error = error.message;
      });
    }
  }

  Future<void> _generateBarcode() async {
    try {
      final next = await ref.read(stockApiProvider).nextBarcode();
      if (mounted) setState(() => _barcode.text = next);
    } on ApiException catch (error) {
      if (mounted) setState(() => _error = error.message);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);

    return AlertDialog(
      title: Text(_isEdit ? t.editItem : t.addItem),
      content: SizedBox(
        width: 560,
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
                Row(
                  children: [
                    Expanded(
                      child: AppTextField(
                        label: t.itemCode,
                        controller: _code,
                        validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                      ),
                    ),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(
                      child: AppTextField(
                        label: t.itemName,
                        controller: _nameEn,
                        validator: (value) => (value == null || value.trim().isEmpty) ? t.fieldRequired : null,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: AppSpacing.md),
                Row(
                  children: [
                    Expanded(child: AppTextField(label: t.itemNameAr, controller: _nameAr)),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(
                      child: DropdownButtonFormField<String>(
                        initialValue: _unit,
                        decoration: InputDecoration(labelText: t.unit),
                        items: [
                          DropdownMenuItem(value: 'piece', child: Text(t.unitPiece)),
                          DropdownMenuItem(value: 'kg', child: Text(t.unitKg)),
                          DropdownMenuItem(value: 'box', child: Text(t.unitBox)),
                          DropdownMenuItem(value: 'm', child: Text(t.unitMeter)),
                        ],
                        onChanged: (value) => setState(() => _unit = value ?? 'piece'),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: AppSpacing.md),
                Row(
                  children: [
                    Expanded(child: AppTextField(label: t.purchasePrice, controller: _purchase, keyboardType: TextInputType.number)),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(child: AppTextField(label: t.salePrice, controller: _sale, keyboardType: TextInputType.number)),
                    const SizedBox(width: AppSpacing.md),
                    Expanded(child: AppTextField(label: t.lowStockThreshold, controller: _threshold, keyboardType: TextInputType.number)),
                  ],
                ),
                const SizedBox(height: AppSpacing.md),
                AppTextField(label: t.category, controller: _category),
                const SizedBox(height: AppSpacing.md),
                Row(
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    // A USB scanner types straight into this field, so a manufacturer barcode can be
                    // captured by scanning the product.
                    Expanded(child: AppTextField(label: t.barcode, controller: _barcode)),
                    const SizedBox(width: AppSpacing.md),
                    OutlinedButton.icon(
                      onPressed: _saving ? null : _generateBarcode,
                      icon: const Icon(Icons.qr_code_2_outlined),
                      label: Text(t.generateBarcode),
                    ),
                  ],
                ),
                Align(
                  alignment: AlignmentDirectional.centerStart,
                  child: Padding(
                    padding: const EdgeInsets.only(top: AppSpacing.xs),
                    child: Text(t.manualBarcodeHint, style: Theme.of(context).textTheme.bodySmall),
                  ),
                ),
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
