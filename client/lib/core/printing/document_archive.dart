import 'dart:io';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../pdf/image_pdf.dart';
import 'print_renderers.dart';
import 'print_settings.dart';

/// Keeps a PDF copy of every invoice and payment receipt, named by its serial number
/// (`SL-000123.pdf`, `PY-000045.pdf`), in the Invoices folder. Works offline.
class DocumentArchive {
  DocumentArchive(this._settings);

  final PrintSettings Function() _settings;

  /// PDFs are rendered sharper than the thermal printer (300 dpi) and as wide as an 80 mm receipt.
  static const int _pdfDpi = 300;

  /// Default: next to the shared database when installed (C:\ProgramData\FinancialWorkspace\Invoices),
  /// otherwise Documents\FinancialWorkspace\Invoices.
  static String defaultFolder() {
    final programData = Platform.environment['ProgramData'];
    if (programData != null && Directory('$programData\\FinancialWorkspace').existsSync()) {
      return '$programData\\FinancialWorkspace\\Invoices';
    }
    final profile = Platform.environment['USERPROFILE'] ?? Directory.current.path;
    return '$profile\\Documents\\FinancialWorkspace\\Invoices';
  }

  String get folder {
    final configured = _settings().invoicesFolder.trim();
    return configured.isEmpty ? defaultFolder() : configured;
  }

  /// Saves [receipt] as `<serial>.pdf`. Returns the file path, or null when saving is turned off.
  Future<String?> save(ReceiptData receipt, String serial) async {
    if (!_settings().saveInvoicePdfs) return null;
    final page = await PrintRenderers.receipt(receipt, paperWidthMm: 80, dpi: _pdfDpi);
    final bytes = imagePdf(rgba: page.rgba, width: page.width, height: page.height, dpi: _pdfDpi);
    final directory = Directory(folder);
    await directory.create(recursive: true);
    final file = File('${directory.path}${Platform.pathSeparator}${safeFileName(serial)}.pdf');
    await file.writeAsBytes(bytes, flush: true);
    return file.path;
  }

  /// Opens the Invoices folder in File Explorer.
  Future<void> openFolder() async {
    final directory = Directory(folder);
    await directory.create(recursive: true);
    await Process.start('explorer.exe', [directory.path]);
  }

  static String safeFileName(String serial) => serial.trim().replaceAll(RegExp(r'[\\/:*?"<>|\s]+'), '_');
}

final documentArchiveProvider =
    Provider<DocumentArchive>((ref) => DocumentArchive(() => ref.read(printSettingsProvider)));
