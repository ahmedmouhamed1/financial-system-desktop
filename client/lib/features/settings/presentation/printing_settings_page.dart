import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme/tokens.dart';
import '../../../core/money/money.dart';
import '../../../core/printing/document_archive.dart';
import '../../../core/printing/print_renderers.dart';
import '../../../core/printing/print_service.dart';
import '../../../core/printing/print_settings.dart';
import '../../../core/startup/windows_startup.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../../l10n/app_localizations.dart';

/// Printers for this PC: label printer and size, receipt printer and width, cash drawer, receipt header.
class PrintingSettingsPage extends ConsumerStatefulWidget {
  const PrintingSettingsPage({super.key});

  @override
  ConsumerState<PrintingSettingsPage> createState() => _PrintingSettingsPageState();
}

class _PrintingSettingsPageState extends ConsumerState<PrintingSettingsPage> {
  late PrintSettings _draft;
  late final TextEditingController _labelWidth;
  late final TextEditingController _labelHeight;
  late final TextEditingController _shopName;
  late final TextEditingController _shopPhone;
  late final TextEditingController _footer;
  late final TextEditingController _invoicesFolder;
  bool _busy = false;
  bool? _startWithWindows;

  @override
  void initState() {
    super.initState();
    _draft = ref.read(printSettingsProvider);
    _labelWidth = TextEditingController(text: _draft.labelWidthMm.toStringAsFixed(0));
    _labelHeight = TextEditingController(text: _draft.labelHeightMm.toStringAsFixed(0));
    _shopName = TextEditingController(text: _draft.shopName);
    _shopPhone = TextEditingController(text: _draft.shopPhone);
    _footer = TextEditingController(text: _draft.receiptFooter);
    _invoicesFolder = TextEditingController(text: _draft.invoicesFolder);
    WindowsStartup.isEnabled().then((value) {
      if (mounted) setState(() => _startWithWindows = value);
    });
  }

  Future<void> _toggleStartup(bool enabled) async {
    try {
      await WindowsStartup.setEnabled(enabled);
      if (mounted) setState(() => _startWithWindows = enabled);
    } on Object catch (error) {
      if (mounted) _show(error.toString());
    }
  }

  @override
  void dispose() {
    _labelWidth.dispose();
    _labelHeight.dispose();
    _shopName.dispose();
    _shopPhone.dispose();
    _footer.dispose();
    _invoicesFolder.dispose();
    super.dispose();
  }

  PrintSettings _collect() => _draft.copyWith(
        labelWidthMm: (double.tryParse(_labelWidth.text) ?? _draft.labelWidthMm).clamp(15, 110),
        labelHeightMm: (double.tryParse(_labelHeight.text) ?? _draft.labelHeightMm).clamp(10, 150),
        shopName: _shopName.text.trim(),
        shopPhone: _shopPhone.text.trim(),
        receiptFooter: _footer.text.trim(),
        invoicesFolder: _invoicesFolder.text.trim(),
      );

  Future<void> _save() async {
    await ref.read(printSettingsProvider.notifier).save(_collect());
    if (mounted) _show(AppLocalizations.of(context).saved);
  }

  Future<void> _run(Future<void> Function(PrintService service) action) async {
    await _save();
    setState(() => _busy = true);
    try {
      await action(ref.read(printServiceProvider));
    } on Object catch (error) {
      if (mounted) _show('${AppLocalizations.of(context).printFailed}: $error');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  void _show(String message) =>
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final printers = ref.watch(installedPrintersProvider).valueOrNull ?? const <String>[];

    Widget printerPicker(String label, String? value, void Function(String?) onChanged) {
      final options = <String?>[null, ...printers];
      if (value != null && !printers.contains(value)) options.add(value);
      return DropdownButtonFormField<String?>(
        initialValue: value,
        isExpanded: true,
        decoration: InputDecoration(labelText: label),
        items: [
          for (final option in options)
            DropdownMenuItem(value: option, child: Text(option ?? t.windowsDefaultPrinter, overflow: TextOverflow.ellipsis)),
        ],
        onChanged: onChanged,
      );
    }

    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.lg),
      child: ConstrainedBox(
        constraints: const BoxConstraints(maxWidth: 760),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(t.printing, style: theme.textTheme.headlineMedium),
            const SizedBox(height: AppSpacing.lg),
            Card(
              child: Padding(
                padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md, vertical: AppSpacing.sm),
                child: SwitchListTile(
                  contentPadding: EdgeInsets.zero,
                  secondary: const Icon(Icons.power_settings_new),
                  title: Text(t.startWithWindows),
                  subtitle: Text(t.thisPc),
                  value: _startWithWindows ?? false,
                  onChanged: _startWithWindows == null ? null : _toggleStartup,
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
                    Text(t.printLabels, style: theme.textTheme.titleLarge),
                    const SizedBox(height: AppSpacing.md),
                    printerPicker(t.labelPrinter, _draft.labelPrinter,
                        (value) => setState(() => _draft = _draft.copyWith(labelPrinter: () => value))),
                    const SizedBox(height: AppSpacing.md),
                    Row(
                      children: [
                        Expanded(child: AppTextField(label: '${t.labelSize} · ${t.width}', controller: _labelWidth, keyboardType: TextInputType.number)),
                        const SizedBox(width: AppSpacing.md),
                        Expanded(child: AppTextField(label: '${t.labelSize} · ${t.height}', controller: _labelHeight, keyboardType: TextInputType.number)),
                      ],
                    ),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(t.showNameOnLabel),
                      value: _draft.labelShowName,
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(labelShowName: value)),
                    ),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(t.showPriceOnLabel),
                      value: _draft.labelShowPrice,
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(labelShowPrice: value)),
                    ),
                    Align(
                      alignment: AlignmentDirectional.centerStart,
                      child: OutlinedButton.icon(
                        onPressed: _busy
                            ? null
                            : () => _run((service) => service.printLabels([
                                  (const LabelData(name: 'Test label / ملصق تجريبي', barcodeValue: '2000000000015', priceText: '12.50'), 1),
                                ])),
                        icon: const Icon(Icons.print_outlined),
                        label: Text(t.testPrint),
                      ),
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
                    Text(t.printReceipt, style: theme.textTheme.titleLarge),
                    const SizedBox(height: AppSpacing.md),
                    printerPicker(t.receiptPrinter, _draft.receiptPrinter,
                        (value) => setState(() => _draft = _draft.copyWith(receiptPrinter: () => value))),
                    const SizedBox(height: AppSpacing.md),
                    DropdownButtonFormField<double>(
                      initialValue: _draft.receiptWidthMm >= 80 ? 80 : 58,
                      decoration: InputDecoration(labelText: t.receiptWidth),
                      items: const [
                        DropdownMenuItem(value: 58, child: Text('58 mm')),
                        DropdownMenuItem(value: 80, child: Text('80 mm')),
                      ],
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(receiptWidthMm: value ?? 58)),
                    ),
                    const SizedBox(height: AppSpacing.md),
                    AppTextField(label: t.shopName, controller: _shopName),
                    const SizedBox(height: AppSpacing.md),
                    AppTextField(label: t.shopPhone, controller: _shopPhone),
                    const SizedBox(height: AppSpacing.md),
                    AppTextField(label: t.receiptFooter, controller: _footer),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(t.autoPrintReceipt),
                      value: _draft.autoPrintReceipt,
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(autoPrintReceipt: value)),
                    ),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(t.openDrawerAfterSale),
                      value: _draft.openCashDrawer,
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(openCashDrawer: value)),
                    ),
                    Wrap(
                      spacing: AppSpacing.md,
                      children: [
                        OutlinedButton.icon(
                          onPressed: _busy
                              ? null
                              : () => _run((service) => service.printReceipt(ReceiptData(
                                    shopName: _shopName.text.trim().isEmpty ? kBrandName : _shopName.text.trim(),
                                    shopPhone: _shopPhone.text.trim(),
                                    number: '${t.receiptNumber} TEST',
                                    dateText: DateTime.now().toString().substring(0, 16),
                                    rtl: Directionality.of(context) == TextDirection.rtl,
                                    lines: const [
                                      ReceiptLine(name: 'Test item / صنف تجريبي', quantityText: '2', unitPriceText: '10.00', totalText: '20.00'),
                                    ],
                                    totals: [(t.subtotal, Money.parse('20').toApiString())],
                                    grandTotalLabel: t.total,
                                    grandTotalText: '20.00',
                                    footer: _footer.text.trim().isEmpty ? t.thankYou : _footer.text.trim(),
                                  ))),
                          icon: const Icon(Icons.receipt_long_outlined),
                          label: Text(t.testPrint),
                        ),
                        OutlinedButton.icon(
                          onPressed: _busy ? null : () => _run((service) => service.openCashDrawer()),
                          icon: const Icon(Icons.point_of_sale_outlined),
                          label: Text(t.openDrawer),
                        ),
                      ],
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
                    Text(t.invoicesPdf, style: theme.textTheme.titleLarge),
                    SwitchListTile(
                      contentPadding: EdgeInsets.zero,
                      title: Text(t.saveInvoicePdfs),
                      value: _draft.saveInvoicePdfs,
                      onChanged: (value) => setState(() => _draft = _draft.copyWith(saveInvoicePdfs: value)),
                    ),
                    TextField(
                      controller: _invoicesFolder,
                      decoration: InputDecoration(
                        labelText: t.invoicesFolder,
                        hintText: DocumentArchive.defaultFolder(),
                        helperText: DocumentArchive.defaultFolder(),
                      ),
                    ),
                    const SizedBox(height: AppSpacing.sm),
                    Align(
                      alignment: AlignmentDirectional.centerStart,
                      child: OutlinedButton.icon(
                        onPressed: () async {
                          await _save();
                          await ref.read(documentArchiveProvider).openFolder();
                        },
                        icon: const Icon(Icons.folder_open_outlined),
                        label: Text(t.openFolder),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            const SizedBox(height: AppSpacing.lg),
            Align(
              alignment: AlignmentDirectional.centerEnd,
              child: FilledButton(onPressed: _busy ? null : _save, child: Text(t.save)),
            ),
          ],
        ),
      ),
    );
  }
}
