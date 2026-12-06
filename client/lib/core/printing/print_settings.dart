import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// The shop's brand, printed in bold at the top middle of every receipt and invoice.
const String kBrandName = 'Top Electric';

/// Printer choices for this PC (not shared with other PCs, so they live in a local file rather than in
/// the workspace settings): `%APPDATA%\FinancialWorkspace\printing.json`.
///
/// Defaults match the shop's Xprinter XP-233B (paper 20-60 mm): 40 x 30 mm labels and 58 mm receipts.
@immutable
class PrintSettings {
  const PrintSettings({
    this.labelPrinter,
    this.receiptPrinter,
    this.labelWidthMm = 40,
    this.labelHeightMm = 30,
    this.receiptWidthMm = 58,
    this.autoPrintReceipt = true,
    this.openCashDrawer = false,
    this.shopName = kBrandName,
    this.shopPhone = '',
    this.receiptFooter = '',
    this.labelShowPrice = true,
    this.labelShowName = true,
    this.saveInvoicePdfs = true,
    this.invoicesFolder = '',
  });

  factory PrintSettings.fromJson(Map<String, dynamic> json) => PrintSettings(
        labelPrinter: json['labelPrinter'] as String?,
        receiptPrinter: json['receiptPrinter'] as String?,
        labelWidthMm: (json['labelWidthMm'] as num?)?.toDouble() ?? 40,
        labelHeightMm: (json['labelHeightMm'] as num?)?.toDouble() ?? 30,
        receiptWidthMm: (json['receiptWidthMm'] as num?)?.toDouble() ?? 58,
        autoPrintReceipt: json['autoPrintReceipt'] as bool? ?? true,
        openCashDrawer: json['openCashDrawer'] as bool? ?? false,
        shopName: (json['shopName'] as String?)?.trim().isNotEmpty == true ? json['shopName'] as String : kBrandName,
        shopPhone: json['shopPhone'] as String? ?? '',
        receiptFooter: json['receiptFooter'] as String? ?? '',
        labelShowPrice: json['labelShowPrice'] as bool? ?? true,
        labelShowName: json['labelShowName'] as bool? ?? true,
        saveInvoicePdfs: json['saveInvoicePdfs'] as bool? ?? true,
        invoicesFolder: json['invoicesFolder'] as String? ?? '',
      );

  /// Windows printer names. Null means "the Windows default printer".
  final String? labelPrinter;
  final String? receiptPrinter;

  final double labelWidthMm;
  final double labelHeightMm;

  /// Paper width of the receipt roll: 58 or 80 mm.
  final double receiptWidthMm;

  final bool autoPrintReceipt;

  /// Sends the ESC/POS drawer pulse through the receipt printer after a cash sale.
  final bool openCashDrawer;

  final String shopName;
  final String shopPhone;
  final String receiptFooter;
  final bool labelShowPrice;
  final bool labelShowName;

  /// Keep a PDF of every invoice and payment receipt, named by its serial number.
  final bool saveInvoicePdfs;

  /// Where the PDFs go; empty means the default (see DocumentArchive.defaultFolder).
  final String invoicesFolder;

  Map<String, dynamic> toJson() => {
        'labelPrinter': labelPrinter,
        'receiptPrinter': receiptPrinter,
        'labelWidthMm': labelWidthMm,
        'labelHeightMm': labelHeightMm,
        'receiptWidthMm': receiptWidthMm,
        'autoPrintReceipt': autoPrintReceipt,
        'openCashDrawer': openCashDrawer,
        'shopName': shopName,
        'shopPhone': shopPhone,
        'receiptFooter': receiptFooter,
        'labelShowPrice': labelShowPrice,
        'labelShowName': labelShowName,
        'saveInvoicePdfs': saveInvoicePdfs,
        'invoicesFolder': invoicesFolder,
      };

  PrintSettings copyWith({
    String? Function()? labelPrinter,
    String? Function()? receiptPrinter,
    double? labelWidthMm,
    double? labelHeightMm,
    double? receiptWidthMm,
    bool? autoPrintReceipt,
    bool? openCashDrawer,
    String? shopName,
    String? shopPhone,
    String? receiptFooter,
    bool? labelShowPrice,
    bool? labelShowName,
    bool? saveInvoicePdfs,
    String? invoicesFolder,
  }) =>
      PrintSettings(
        labelPrinter: labelPrinter != null ? labelPrinter() : this.labelPrinter,
        receiptPrinter: receiptPrinter != null ? receiptPrinter() : this.receiptPrinter,
        labelWidthMm: labelWidthMm ?? this.labelWidthMm,
        labelHeightMm: labelHeightMm ?? this.labelHeightMm,
        receiptWidthMm: receiptWidthMm ?? this.receiptWidthMm,
        autoPrintReceipt: autoPrintReceipt ?? this.autoPrintReceipt,
        openCashDrawer: openCashDrawer ?? this.openCashDrawer,
        shopName: shopName ?? this.shopName,
        shopPhone: shopPhone ?? this.shopPhone,
        receiptFooter: receiptFooter ?? this.receiptFooter,
        labelShowPrice: labelShowPrice ?? this.labelShowPrice,
        labelShowName: labelShowName ?? this.labelShowName,
        saveInvoicePdfs: saveInvoicePdfs ?? this.saveInvoicePdfs,
        invoicesFolder: invoicesFolder ?? this.invoicesFolder,
      );
}

class PrintSettingsController extends StateNotifier<PrintSettings> {
  PrintSettingsController() : super(const PrintSettings()) {
    _load();
  }

  static File? _file() {
    final appData = Platform.environment['APPDATA'];
    if (appData == null || appData.isEmpty) return null;
    return File('$appData${Platform.pathSeparator}FinancialWorkspace${Platform.pathSeparator}printing.json');
  }

  Future<void> _load() async {
    final file = _file();
    if (file == null || !await file.exists()) return;
    try {
      state = PrintSettings.fromJson(jsonDecode(await file.readAsString()) as Map<String, dynamic>);
    } on Object catch (error) {
      debugPrint('Could not read printing settings: $error');
    }
  }

  Future<void> save(PrintSettings settings) async {
    state = settings;
    final file = _file();
    if (file == null) return;
    await file.parent.create(recursive: true);
    await file.writeAsString(const JsonEncoder.withIndent('  ').convert(settings.toJson()));
  }
}

final printSettingsProvider =
    StateNotifierProvider<PrintSettingsController, PrintSettings>((ref) => PrintSettingsController());
