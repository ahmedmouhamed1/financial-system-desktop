import 'dart:isolate';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'print_renderers.dart';
import 'print_settings.dart';
import 'windows_printing.dart';

/// High-level printing used by the screens: labels, receipts and the cash drawer.
/// Everything goes through the local Windows spooler; no network or cloud service is involved.
class PrintService {
  PrintService(this._settings);

  final PrintSettings Function() _settings;

  String _resolve(String? configured) {
    final name = (configured != null && configured.isNotEmpty) ? configured : WindowsPrinting.defaultPrinter();
    if (name == null) throw PrintException('No printer is selected and Windows has no default printer.');
    return name;
  }

  /// Prints [copies] labels for each entry of [labels].
  Future<void> printLabels(List<(LabelData, int)> labels) async {
    final settings = _settings();
    final printer = _resolve(settings.labelPrinter);
    final dpi = WindowsPrinting.printerDpi(printer);

    final pages = <RenderedPage>[];
    for (final (label, copies) in labels) {
      final page = await PrintRenderers.label(
        label,
        widthMm: settings.labelWidthMm,
        heightMm: settings.labelHeightMm,
        dpi: dpi,
        showName: settings.labelShowName,
        showPrice: settings.labelShowPrice,
      );
      for (var i = 0; i < copies; i++) {
        pages.add(page);
      }
    }
    if (pages.isEmpty) return;

    final width = settings.labelWidthMm;
    final height = settings.labelHeightMm;
    await Isolate.run(() => WindowsPrinting.printBitmaps(
          printerName: printer,
          documentName: 'Labels',
          pages: pages,
          pageWidthMm: width,
          pageHeightMm: height,
        ));
  }

  Future<void> printReceipt(ReceiptData receipt, {bool openDrawer = false}) async {
    final settings = _settings();
    final printer = _resolve(settings.receiptPrinter);
    final dpi = WindowsPrinting.printerDpi(printer);
    final page = await PrintRenderers.receipt(receipt, paperWidthMm: settings.receiptWidthMm, dpi: dpi);
    final widthMm = settings.receiptWidthMm;
    final heightMm = page.height / dpi * 25.4;

    await Isolate.run(() => WindowsPrinting.printBitmaps(
          printerName: printer,
          documentName: 'Receipt ${receipt.number}',
          pages: [page],
          pageWidthMm: widthMm,
          pageHeightMm: heightMm,
        ));

    if (openDrawer) {
      await openCashDrawer();
    }
  }

  Future<void> openCashDrawer() async {
    final printer = _resolve(_settings().receiptPrinter);
    await Isolate.run(() => WindowsPrinting.sendRaw(printer, WindowsPrinting.openDrawerCommand, documentName: 'Drawer'));
  }
}

final printServiceProvider = Provider<PrintService>((ref) => PrintService(() => ref.read(printSettingsProvider)));

final installedPrintersProvider = FutureProvider<List<String>>((ref) async => WindowsPrinting.listPrinters());
