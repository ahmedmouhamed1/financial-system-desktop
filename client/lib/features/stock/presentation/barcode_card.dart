import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/providers.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/barcode/barcode_painter.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/printing/print_renderers.dart';
import '../../../core/printing/print_service.dart';
import '../../../core/printing/print_settings.dart';
import '../../../l10n/app_localizations.dart';
import '../../auth/application/auth_controller.dart';
import '../data/stock_api.dart';
import '../domain/stock_models.dart';

/// Builds the label content for an item in the active language.
LabelData labelFor(StockItem item, String language, String locale) => LabelData(
      name: item.displayName(language),
      barcodeValue: item.labelValue,
      // Items sold by length show the price per meter.
      priceText: '${formatMoney(item.salePrice, locale: locale, symbol: 'EGP')}'
          '${item.unit == 'm' ? (language == 'ar' ? ' / متر' : ' / m') : ''}',
      rtl: language == 'ar' && (item.nameAr?.trim().isNotEmpty ?? false),
    );

/// Item detail: shows the barcode, generates one when missing and prints labels.
class BarcodeCard extends ConsumerStatefulWidget {
  const BarcodeCard({super.key, required this.item, required this.onChanged});

  final StockItem item;
  final VoidCallback onChanged;

  @override
  ConsumerState<BarcodeCard> createState() => _BarcodeCardState();
}

class _BarcodeCardState extends ConsumerState<BarcodeCard> {
  bool _busy = false;

  Future<void> _generate() async {
    setState(() => _busy = true);
    try {
      await ref.read(stockApiProvider).generateBarcode(widget.item.id);
      widget.onChanged();
    } on ApiException catch (error) {
      _show(error.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _print() async {
    final copies = await showLabelCopiesDialog(context, initial: widget.item.quantityOnHand.ceil().clamp(1, 500));
    if (copies == null || !mounted) return;
    final language = ref.read(activeLanguageCodeProvider);
    final locale = contextLocale(context);
    setState(() => _busy = true);
    try {
      await ref.read(printServiceProvider).printLabels([(labelFor(widget.item, language, locale), copies)]);
    } on Object catch (error) {
      if (mounted) _show('${AppLocalizations.of(context).printFailed}: $error');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  void _show(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final item = widget.item;
    final settings = ref.watch(printSettingsProvider);
    final hasBarcode = item.barcode != null && item.barcode!.isNotEmpty;

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            SizedBox(
              width: 280,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(t.barcode, style: theme.textTheme.titleLarge),
                  const SizedBox(height: AppSpacing.sm),
                  BarcodeView(value: item.labelValue, height: 72),
                  if (!hasBarcode)
                    Padding(
                      padding: const EdgeInsets.only(top: AppSpacing.xs),
                      child: Text('${t.itemCode} (Code 128)', style: theme.textTheme.labelSmall),
                    ),
                ],
              ),
            ),
            const SizedBox(width: AppSpacing.lg),
            Expanded(
              child: Wrap(
                spacing: AppSpacing.md,
                runSpacing: AppSpacing.md,
                children: [
                  FilledButton.icon(
                    onPressed: _busy ? null : _print,
                    icon: const Icon(Icons.print_outlined),
                    label: Text(t.printLabels),
                  ),
                  if (!hasBarcode && (ref.watch(authControllerProvider).user?.role.canManageStock ?? false))
                    OutlinedButton.icon(
                      onPressed: _busy ? null : _generate,
                      icon: const Icon(Icons.qr_code_2_outlined),
                      label: Text(t.generateBarcode),
                    ),
                  Text(
                    '${t.labelSize}: ${settings.labelWidthMm.toStringAsFixed(0)} x ${settings.labelHeightMm.toStringAsFixed(0)}',
                    style: theme.textTheme.bodySmall,
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Asks how many labels to print. Enter confirms, Esc cancels.
Future<int?> showLabelCopiesDialog(BuildContext context, {int initial = 1}) {
  final controller = TextEditingController(text: '$initial');
  final t = AppLocalizations.of(context);
  int? parse() {
    final value = int.tryParse(controller.text.trim());
    return value == null || value < 1 ? null : value.clamp(1, 1000);
  }

  return showDialog<int>(
    context: context,
    builder: (context) => AlertDialog(
      title: Text(t.printLabels),
      content: TextField(
        controller: controller,
        autofocus: true,
        keyboardType: TextInputType.number,
        inputFormatters: [FilteringTextInputFormatter.digitsOnly],
        decoration: InputDecoration(labelText: t.labelCopies),
        onSubmitted: (_) => Navigator.of(context).pop(parse()),
      ),
      actions: [
        TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(t.cancel)),
        FilledButton(onPressed: () => Navigator.of(context).pop(parse()), child: Text(t.printLabels)),
      ],
    ),
  );
}
