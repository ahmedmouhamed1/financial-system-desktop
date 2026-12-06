import '../../../core/format/formatters.dart';
import '../../../core/money/money.dart';
import '../../../core/printing/print_renderers.dart';
import '../../../core/printing/print_settings.dart';
import '../../../l10n/app_localizations.dart';
import '../../clients/domain/client_account_models.dart';
import '../domain/sale_models.dart';

/// Receipt / invoice content for a posted sale. Used for the printed receipt and the saved PDF.
ReceiptData saleReceipt({
  required Sale sale,
  required AppLocalizations t,
  required String locale,
  required String language,
  required PrintSettings settings,
  String? customerName,
  String? customerPhone,
  Money? tendered,
  Map<String, String> unitSuffixes = const {},
}) {
  String money(Money value) => formatMoney(value, locale: locale, symbol: '');
  final change = tendered == null ? null : (sale.changeDue ?? (tendered - sale.total));

  return ReceiptData(
    shopName: settings.shopName.trim().isEmpty ? kBrandName : settings.shopName,
    shopPhone: settings.shopPhone,
    number: '${t.receiptNumber} ${sale.number}',
    dateText: formatDateTime(sale.dateUtc, locale: locale),
    rtl: language == 'ar',
    lines: [
      for (final line in sale.lines)
        ReceiptLine(
          name: line.itemName,
          // "2.5 m x 12.50" for items sold by the meter.
          quantityText: '${formatQuantity(line.quantity, locale: locale)}${unitSuffixes[line.stockItemId] ?? ''}',
          unitPriceText: money(line.unitPrice),
          totalText: money(line.lineTotal),
        ),
    ],
    totals: [
      if (customerName != null) (customerName, customerPhone ?? ''),
      (t.subtotal, money(sale.subtotal)),
      if (!sale.discount.isZero) (t.discount, money(sale.discount)),
      if (!sale.remaining.isZero) ...[
        (t.paidNow, money(sale.paidNow)),
        (t.remaining, money(sale.remaining)),
      ],
      for (final item in sale.schedule)
        ('${t.installment} ${item.installmentNo} · ${formatDate(item.dueDate, locale: locale)}', money(item.amount)),
    ],
    grandTotalLabel: t.total,
    grandTotalText: formatMoney(sale.total, locale: locale, symbol: 'EGP'),
    footer: [
      if (tendered != null) '${t.amountTendered}: ${money(tendered)}   ${t.changeDue}: ${money(change!)}',
      if (settings.receiptFooter.isNotEmpty) settings.receiptFooter else t.thankYou,
    ].join('\n'),
  );
}

/// Receipt content for a customer payment (PY-000001...).
ReceiptData paymentReceipt({
  required ClientPayment payment,
  required AppLocalizations t,
  required String locale,
  required String language,
  required PrintSettings settings,
  required String customerName,
  required String customerPhone,
}) {
  return ReceiptData(
    shopName: settings.shopName.trim().isEmpty ? kBrandName : settings.shopName,
    shopPhone: settings.shopPhone,
    number: '${t.recordPayment} ${payment.number ?? ''}'.trim(),
    dateText: formatDateTime(payment.dateUtc, locale: locale),
    rtl: language == 'ar',
    lines: const [],
    totals: [
      (customerName, customerPhone),
      (t.paymentMethod, payment.method),
      if (payment.note != null && payment.note!.isNotEmpty) (t.note, payment.note!),
    ],
    grandTotalLabel: t.amount,
    grandTotalText: formatMoney(payment.amount, locale: locale, symbol: 'EGP'),
    footer: settings.receiptFooter.isNotEmpty ? settings.receiptFooter : t.thankYou,
  );
}
