import 'dart:math';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/providers.dart';
import '../../../app/router.dart';
import '../../../app/theme/tokens.dart';
import '../../../core/errors/api_exception.dart';
import '../../../core/format/formatters.dart';
import '../../../core/money/money.dart';
import '../../../core/printing/print_renderers.dart';
import '../../../core/printing/print_service.dart';
import '../../../core/printing/print_settings.dart';
import '../../../l10n/app_localizations.dart';
import '../../../core/activity/till_activity.dart';
import '../../../core/api_client.dart';
import '../../../core/format/mobile_number.dart';
import '../../../core/widgets/app_widgets.dart';
import '../../auth/application/auth_controller.dart';
import '../../clients/data/clients_api.dart';
import '../../clients/domain/client_models.dart';
import '../../sales/data/sales_api.dart';
import '../../sales/presentation/sale_receipt.dart';
import '../../../core/printing/document_archive.dart';
import '../../sales/domain/sale_models.dart';
import '../../stock/data/stock_api.dart';
import '../../stock/domain/stock_models.dart';

/// One line of the cashier's cart.
class CartLine {
  CartLine(this.item, this.quantity);

  final StockItem item;
  double quantity;

  Money get total => Money.fromMinorUnits((item.salePrice.minorUnits * quantity).round());
}

/// Cashier screen: built for a keyboard and a USB barcode scanner.
///
/// A USB scanner behaves like a keyboard that types the code and presses Enter, so the scan field keeps
/// the focus: every scan adds the item (or adds one more of it). Typing a name or code and pressing Enter
/// searches. `3*` before a code sells three at once. The function keys drive the rest so the cashier
/// never needs the mouse:
///
/// F2 search · F4 quantity · F8 discount · F9 hold · F12 pay · Del remove line · Esc clear.
class CashierPage extends ConsumerStatefulWidget {
  const CashierPage({super.key});

  @override
  ConsumerState<CashierPage> createState() => _CashierPageState();
}

class _CashierPageState extends ConsumerState<CashierPage> {
  final _scan = TextEditingController();
  final _scanFocus = FocusNode();
  final _tendered = TextEditingController();
  final _tenderedFocus = FocusNode();

  final _phone = TextEditingController();
  final _phoneFocus = FocusNode();

  final List<CartLine> _lines = [];
  final List<(List<CartLine>, Client?)> _held = [];

  /// The customer is required before paying: found or added by mobile number (11 digits, 01...).
  Client? _customer;
  String? _lookedUpPhone;
  bool _customerMissing = false;
  int _selected = -1;
  Money _discount = const Money.zero();
  bool _busy = false;
  String? _message;
  bool _messageIsError = false;
  ReceiptData? _lastReceipt;

  /// "Cash" or "Transfer" (bank transfer). F10 switches.
  String _method = 'Cash';
  final _transferRef = TextEditingController();

  /// The open shift with live income; null until a shift is opened.
  ShiftInfo? _shift;
  bool _shiftLoaded = false;

  @override
  void initState() {
    super.initState();
    _refreshShift();
    WidgetsBinding.instance.addPostFrameCallback((_) => _focusScan());
  }

  // ------------------------------------------------------------------------------------------ shifts

  Future<void> _refreshShift() async {
    try {
      final shift = await ref.read(shiftsApiProvider).current();
      if (mounted) {
        setState(() {
          _shift = shift;
          _shiftLoaded = true;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _shiftLoaded = true);
        _say(error.message, error: true);
      }
    }
  }

  Future<void> _openShift() async {
    final t = AppLocalizations.of(context);
    final amount = await _askNumber(t.openingCash, '0');
    if (amount == null || amount < 0) return;
    try {
      final shift = await ref.read(shiftsApiProvider).open(Money.parse(amount.toStringAsFixed(2)));
      if (mounted) setState(() => _shift = shift);
    } on ApiException catch (error) {
      _say(error.message, error: true);
    }
    _focusScan();
  }

  Future<void> _closeShift() async {
    final t = AppLocalizations.of(context);
    final shift = _shift;
    if (shift == null) return;
    await _refreshShift();
    if (!mounted) return;
    final locale = contextLocale(context);
    final expected = (_shift ?? shift).expectedCash;
    final counted = await _askNumber(
      '${t.countedCash}  (${t.expectedCash}: ${formatMoney(expected, locale: locale, symbol: 'EGP')})',
      expected.toApiString(),
    );
    if (counted == null || counted < 0) {
      _focusScan();
      return;
    }

    try {
      final closed = await ref.read(shiftsApiProvider).close(Money.parse(counted.toStringAsFixed(2)));
      if (!mounted) return;
      setState(() => _shift = null);
      final report = shiftReceipt(
        shift: closed,
        t: t,
        locale: locale,
        language: ref.read(activeLanguageCodeProvider),
        settings: ref.read(printSettingsProvider),
      );
      String? note;
      try {
        note = await ref.read(documentArchiveProvider).save(report, closed.number);
      } on Object catch (error) {
        note = 'PDF: $error';
      }
      try {
        await ref.read(printServiceProvider).printReceipt(report);
      } on Object catch (error) {
        note = '${note ?? ''}\n${t.printFailed}: $error'.trim();
      }
      if (!mounted) return;
      await showDialog<void>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text('${t.shiftReport} ${closed.number}'),
          content: ShiftSummary(shift: closed, note: note),
          actions: [FilledButton(autofocus: true, onPressed: () => Navigator.of(context).pop(), child: const Text('OK'))],
        ),
      );
    } on ApiException catch (error) {
      _say(error.message, error: true);
    }
    _focusScan();
  }

  void _toggleMethod() => setState(() => _method = _method == 'Cash' ? 'Transfer' : 'Cash');

  @override
  void dispose() {
    _transferRef.dispose();
    _scan.dispose();
    _scanFocus.dispose();
    _tendered.dispose();
    _tenderedFocus.dispose();
    _phone.dispose();
    _phoneFocus.dispose();
    super.dispose();
  }

  // ---------------------------------------------------------------------------------------- customer

  void _focusPhone() {
    _phoneFocus.requestFocus();
    _phone.selection = TextSelection(baseOffset: 0, extentOffset: _phone.text.length);
  }

  /// Looks the number up as soon as it is a complete mobile number (or on Enter).
  Future<void> _onPhoneChanged(String raw, {bool submitted = false}) async {
    final t = AppLocalizations.of(context);
    final phone = normalizeMobile(raw);
    if (phone == null) {
      setState(() {
        _customer = null;
        _lookedUpPhone = null;
        _customerMissing = false;
      });
      if (submitted && raw.trim().isNotEmpty) _say(t.phoneInvalid, error: true);
      return;
    }
    if (phone == _lookedUpPhone && !submitted) return;

    try {
      final found = await ref.read(clientsApiProvider).findByPhone(phone);
      if (!mounted) return;
      setState(() {
        _lookedUpPhone = phone;
        _customer = found;
        _customerMissing = found == null;
        _message = null;
      });
      if (found != null) {
        _focusScan();
      } else if (submitted) {
        await _addCustomer();
      }
    } on ApiException catch (error) {
      _say(error.message, error: true);
    }
  }

  Future<void> _addCustomer() async {
    final phone = normalizeMobile(_phone.text);
    if (phone == null) {
      _say(AppLocalizations.of(context).phoneInvalid, error: true);
      _focusPhone();
      return;
    }
    final created = await showDialog<Client>(
      context: context,
      builder: (_) => _NewCustomerDialog(phone: phone),
    );
    if (created != null && mounted) {
      setState(() {
        _customer = created;
        _lookedUpPhone = phone;
        _customerMissing = false;
      });
    }
    _focusScan();
  }

  Money get _subtotal => _lines.fold(const Money.zero(), (sum, line) => sum + line.total);

  Money get _total {
    final value = _subtotal - _discount;
    return value.isNegative ? const Money.zero() : value;
  }

  Money? get _tenderedAmount {
    final text = _tendered.text.trim();
    if (text.isEmpty) return null;
    try {
      return Money.parse(text);
    } on FormatException {
      return null;
    }
  }

  void _focusScan() {
    if (mounted) _scanFocus.requestFocus();
  }

  void _say(String message, {bool error = false}) {
    setState(() {
      _message = message;
      _messageIsError = error;
    });
    if (error) SystemSound.play(SystemSoundType.alert);
  }

  // ----------------------------------------------------------------------------------------- scanning

  Future<void> _onScan(String raw) async {
    final t = AppLocalizations.of(context);
    var text = raw.trim();
    _scan.clear();
    _focusScan();
    if (text.isEmpty) return;

    // "3*CODE" sells three.
    var quantity = 1.0;
    final multiplier = RegExp(r'^(\d+(?:\.\d+)?)\s*\*\s*(.+)$').firstMatch(text);
    if (multiplier != null) {
      quantity = double.parse(multiplier.group(1)!);
      text = multiplier.group(2)!.trim();
    }

    final api = ref.read(stockApiProvider);
    try {
      var item = await api.findByBarcode(text);
      if (item == null) {
        // Not a barcode: search by name or code.
        final page = await api.listItems(search: text, pageSize: 20);
        if (page.items.length == 1) {
          item = page.items.single;
        } else if (page.items.isNotEmpty && mounted) {
          item = await _pickItem(page.items);
        }
      }

      if (item == null) {
        _say('${t.barcodeNotFound}: $text', error: true);
        return;
      }
      await _addWithLength(item, multiplier == null ? null : quantity);
    } on ApiException catch (error) {
      _say(error.message, error: true);
    }
  }

  /// Items sold by length (meters) or weight ask for the amount unless it was typed as "2.5*CODE".
  Future<void> _addWithLength(StockItem item, double? quantity) async {
    if (quantity == null && _isMeasured(item)) {
      final length = await _askNumber(AppLocalizations.of(context).enterLength, '1');
      _focusScan();
      if (length == null || length <= 0) return;
      quantity = length;
    }
    _add(item, quantity ?? 1);
  }

  static bool _isMeasured(StockItem item) => item.unit == 'm' || item.unit == 'kg';

  String _unitSuffix(StockItem item) {
    final t = AppLocalizations.of(context);
    return switch (item.unit) {
      'm' => ' ${t.meterShort}',
      'kg' => ' kg',
      _ => '',
    };
  }

  /// F6: live search by name, code or barcode, for items that have no barcode or a damaged label.
  Future<void> _findItem() async {
    final item = await showDialog<StockItem>(context: context, builder: (_) => const _ItemFinderDialog());
    _focusScan();
    if (item != null) await _addWithLength(item, null);
  }

  void _add(StockItem item, double quantity) {
    setState(() {
      final index = _lines.indexWhere((line) => line.item.id == item.id);
      if (index >= 0) {
        _lines[index].quantity += quantity;
        _selected = index;
      } else {
        _lines.add(CartLine(item, quantity));
        _selected = _lines.length - 1;
      }
      _message = null;
    });
  }

  Future<StockItem?> _pickItem(List<StockItem> items) {
    final language = ref.read(activeLanguageCodeProvider);
    final locale = contextLocale(context);
    return showDialog<StockItem>(
      context: context,
      builder: (context) => SimpleDialog(
        title: Text(AppLocalizations.of(context).pickItem),
        children: [
          SizedBox(
            width: 520,
            height: 420,
            child: ListView(
              children: [
                for (final (index, item) in items.indexed)
                  ListTile(
                    autofocus: index == 0,
                    title: Text(item.displayName(language)),
                    subtitle: Text('${item.code}${item.barcode == null ? '' : '  ·  ${item.barcode}'}'),
                    trailing: Text(formatMoney(item.salePrice, locale: locale, symbol: 'EGP')),
                    onTap: () => Navigator.of(context).pop(item),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }

  // ------------------------------------------------------------------------------------- line editing

  Future<void> _editQuantity() async {
    if (_selected < 0 || _selected >= _lines.length) return;
    final line = _lines[_selected];
    final value = await _askNumber(AppLocalizations.of(context).quantity, line.quantity.toString());
    if (value != null && value > 0) setState(() => line.quantity = value);
    _focusScan();
  }

  Future<void> _editDiscount() async {
    if (_lines.isEmpty) return;
    final value = await _askNumber(AppLocalizations.of(context).discount, _discount.toApiString());
    if (value != null && value >= 0) {
      final discount = Money.parse(value.toStringAsFixed(2));
      setState(() => _discount = discount.compareTo(_subtotal) > 0 ? _subtotal : discount);
    }
    _focusScan();
  }

  void _removeSelected() {
    if (_selected < 0 || _selected >= _lines.length) return;
    setState(() {
      _lines.removeAt(_selected);
      _selected = min(_selected, _lines.length - 1);
    });
  }

  void _clear() {
    setState(() {
      _lines.clear();
      _selected = -1;
      _discount = const Money.zero();
      _tendered.clear();
      _message = null;
      _phone.clear();
      _customer = null;
      _lookedUpPhone = null;
      _customerMissing = false;
    });
    _focusScan();
  }

  void _log(String action, [String? details]) =>
      TillActivity.record(ref.read(apiClientProvider), action, details: details);

  String _cartSummary() => '${_lines.length} lines, ${_total.toApiString()}${_customer == null ? '' : ', ${_customer!.phone}'}';

  /// Esc / "Clear sale" by the cashier (logged); [_clear] alone is also used after a completed sale.
  void _clearByUser() {
    if (_lines.isNotEmpty) _log(TillActivity.cleared, _cartSummary());
    _clear();
  }

  void _hold() {
    if (_lines.isEmpty) return;
    _log(TillActivity.held, _cartSummary());
    setState(() => _held.add((List.of(_lines), _customer)));
    _clear();
  }

  void _resume(int index) {
    _log(TillActivity.resumed);
    setState(() {
      if (_lines.isNotEmpty) _held.add((List.of(_lines), _customer));
      final (lines, customer) = _held.removeAt(index);
      _lines
        ..clear()
        ..addAll(lines);
      _selected = _lines.length - 1;
      _discount = const Money.zero();
      _customer = customer;
      _lookedUpPhone = customer?.phone;
      _phone.text = customer?.phone ?? '';
      _customerMissing = false;
    });
    _focusScan();
  }

  Future<double?> _askNumber(String title, String initial) {
    final controller = TextEditingController(text: initial)
      ..selection = TextSelection(baseOffset: 0, extentOffset: initial.length);
    return showDialog<double>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(title),
        content: TextField(
          controller: controller,
          autofocus: true,
          keyboardType: const TextInputType.numberWithOptions(decimal: true),
          inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.]'))],
          onSubmitted: (value) => Navigator.of(context).pop(double.tryParse(value)),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(AppLocalizations.of(context).cancel)),
          FilledButton(
            onPressed: () => Navigator.of(context).pop(double.tryParse(controller.text)),
            child: Text(AppLocalizations.of(context).save),
          ),
        ],
      ),
    );
  }

  // ------------------------------------------------------------------------------------------- paying

  void _startPayment() {
    if (_lines.isEmpty) return;
    if (_tenderedFocus.hasFocus) {
      _pay();
    } else {
      _tenderedFocus.requestFocus();
      _tendered.selection = TextSelection(baseOffset: 0, extentOffset: _tendered.text.length);
    }
  }

  Future<void> _pay() async {
    if (_lines.isEmpty || _busy) return;
    final t = AppLocalizations.of(context);
    final customer = _customer;
    if (customer == null) {
      _say(t.customerRequired, error: true);
      _focusPhone();
      return;
    }
    if (_shift == null) {
      _say(t.openShiftFirst, error: true);
      return;
    }
    final total = _total;
    final byTransfer = _method == 'Transfer';
    // Change is only for cash; a bank transfer is for the exact total.
    final tendered = byTransfer ? total : (_tenderedAmount ?? total);
    if (tendered.compareTo(total) < 0) {
      _say(t.insufficientCash, error: true);
      return;
    }
    final reference = _transferRef.text.trim();

    setState(() => _busy = true);
    final key = '${DateTime.now().microsecondsSinceEpoch}-${Random().nextInt(1 << 32)}';
    try {
      final sale = await ref.read(salesApiProvider).create(
            clientId: customer.id,
            lines: [
              for (final line in _lines)
                (stockItemId: line.item.id, quantity: line.quantity.toString(), unitPrice: null),
            ],
            discount: _discount.toApiString(),
            paidNow: total.toApiString(),
            paymentMethod: _method,
            amountTendered: byTransfer ? null : tendered.toApiString(),
            notes: byTransfer && reference.isNotEmpty ? 'Transfer ref: $reference' : null,
            idempotencyKey: key,
          );

      ref.invalidate(stockListProvider);
      final receipt = _buildReceipt(sale, byTransfer ? null : tendered, customer, transferReference: byTransfer ? reference : null);
      _lastReceipt = receipt;
      final change = byTransfer ? null : (sale.changeDue ?? (tendered - total));
      _clear();
      setState(() {
        _busy = false;
        _method = 'Cash';
        _transferRef.clear();
      });
      await _refreshShift();
      await _afterSale(receipt, change, sale.number);
    } on ApiException catch (error) {
      setState(() => _busy = false);
      _say(error.message, error: true);
      _focusScan();
    }
  }

  Future<void> _afterSale(ReceiptData receipt, Money? change, String serial) async {
    final t = AppLocalizations.of(context);
    final settings = ref.read(printSettingsProvider);
    final printer = ref.read(printServiceProvider);
    final locale = contextLocale(context);

    // Every invoice is kept as a PDF named by its serial number (Invoices\SL-000123.pdf).
    String? savedPdf;
    String? printError;
    try {
      savedPdf = await ref.read(documentArchiveProvider).save(receipt, serial);
    } on Object catch (error) {
      printError = 'PDF: $error';
    }

    // The drawer opens only for cash sales.
    final openDrawer = settings.openCashDrawer && change != null;
    if (settings.autoPrintReceipt) {
      try {
        await printer.printReceipt(receipt, openDrawer: openDrawer);
      } on Object catch (error) {
        printError = '${t.printFailed}: $error';
      }
    } else if (openDrawer) {
      try {
        await printer.openCashDrawer();
      } on Object catch (error) {
        printError = '${t.printFailed}: $error';
      }
    }

    if (!mounted) return;
    await showDialog<void>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(t.saleCompleted),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (change == null)
              Text(t.paidByTransfer, style: Theme.of(context).textTheme.headlineSmall)
            else ...[
              Text(t.changeDue, style: Theme.of(context).textTheme.titleMedium),
              const SizedBox(height: AppSpacing.sm),
              Text(
                formatMoney(change, locale: locale, symbol: 'EGP'),
                style: Theme.of(context).textTheme.displaySmall?.copyWith(color: AppColors.success, fontWeight: FontWeight.bold),
              ),
            ],
            if (savedPdf != null) ...[
              const SizedBox(height: AppSpacing.md),
              Text(savedPdf, style: Theme.of(context).textTheme.bodySmall),
            ],
            if (printError != null) ...[
              const SizedBox(height: AppSpacing.md),
              Text(printError, style: TextStyle(color: Theme.of(context).colorScheme.error)),
            ],
          ],
        ),
        actions: [
          FilledButton(autofocus: true, onPressed: () => Navigator.of(context).pop(), child: const Text('OK')),
        ],
      ),
    );
    _focusScan();
  }

  ReceiptData _buildReceipt(Sale sale, Money? tendered, Client customer, {String? transferReference}) => saleReceipt(
        sale: sale,
        t: AppLocalizations.of(context),
        locale: contextLocale(context),
        language: ref.read(activeLanguageCodeProvider),
        settings: ref.read(printSettingsProvider),
        customerName: customer.name,
        customerPhone: customer.phone,
        tendered: tendered,
        transferReference: transferReference,
        unitSuffixes: {for (final line in _lines) line.item.id: _unitSuffix(line.item)},
      );

  Future<void> _reprint() async {
    final receipt = _lastReceipt;
    if (receipt == null) return;
    try {
      await ref.read(printServiceProvider).printReceipt(receipt);
      _log(TillActivity.receiptReprinted, receipt.number);
    } on Object catch (error) {
      if (mounted) _say('${AppLocalizations.of(context).printFailed}: $error', error: true);
    }
    _focusScan();
  }

  Future<void> _openDrawer() async {
    try {
      await ref.read(printServiceProvider).openCashDrawer();
      _log(TillActivity.drawerOpened);
    } on Object catch (error) {
      if (mounted) _say('${AppLocalizations.of(context).printFailed}: $error', error: true);
    }
    _focusScan();
  }

  // -------------------------------------------------------------------------------------------- build

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final locale = contextLocale(context);
    final language = ref.watch(activeLanguageCodeProvider);
    String money(Money value) => formatMoney(value, locale: locale, symbol: 'EGP');

    final tendered = _tenderedAmount;
    final change = tendered == null ? null : tendered - _total;
    final isCashier = ref.watch(authControllerProvider).user?.role.isCashier ?? false;

    return CallbackShortcuts(
      bindings: {
        const SingleActivator(LogicalKeyboardKey.f2): _focusScan,
        const SingleActivator(LogicalKeyboardKey.f3): _focusPhone,
        const SingleActivator(LogicalKeyboardKey.f4): _editQuantity,
        const SingleActivator(LogicalKeyboardKey.f8): _editDiscount,
        const SingleActivator(LogicalKeyboardKey.f6): _findItem,
        const SingleActivator(LogicalKeyboardKey.f10): _toggleMethod,
        const SingleActivator(LogicalKeyboardKey.f9): _hold,
        const SingleActivator(LogicalKeyboardKey.f12): _startPayment,
        const SingleActivator(LogicalKeyboardKey.escape): _clearByUser,
        const SingleActivator(LogicalKeyboardKey.delete): () {
          if (_scan.text.isEmpty) _removeSelected();
        },
        const SingleActivator(LogicalKeyboardKey.arrowUp): () {
          if (_lines.isNotEmpty) setState(() => _selected = max(0, _selected - 1));
        },
        const SingleActivator(LogicalKeyboardKey.arrowDown): () {
          if (_lines.isNotEmpty) setState(() => _selected = min(_lines.length - 1, _selected + 1));
        },
        const SingleActivator(LogicalKeyboardKey.add): () {
          if (_selected >= 0 && _scan.text.isEmpty) setState(() => _lines[_selected].quantity += 1);
        },
        const SingleActivator(LogicalKeyboardKey.numpadAdd): () {
          if (_selected >= 0 && _scan.text.isEmpty) setState(() => _lines[_selected].quantity += 1);
        },
        const SingleActivator(LogicalKeyboardKey.numpadSubtract): () {
          if (_selected >= 0 && _scan.text.isEmpty && _lines[_selected].quantity > 1) {
            setState(() => _lines[_selected].quantity -= 1);
          }
        },
      },
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            // ------------------------------------------------------------------ cart
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  TextField(
                    controller: _scan,
                    focusNode: _scanFocus,
                    autofocus: true,
                    enabled: !_busy,
                    style: theme.textTheme.titleLarge,
                    decoration: InputDecoration(
                      prefixIcon: const Icon(Icons.qr_code_scanner, size: 32),
                      suffixIcon: TextButton.icon(
                        onPressed: _findItem,
                        icon: const Icon(Icons.manage_search),
                        label: Text('${t.findItem} (F6)'),
                      ),
                      hintText: t.scanHint,
                      border: const OutlineInputBorder(),
                    ),
                    onSubmitted: _onScan,
                  ),
                  if (_message != null)
                    Padding(
                      padding: const EdgeInsets.only(top: AppSpacing.sm),
                      child: Text(
                        _message!,
                        style: theme.textTheme.titleMedium?.copyWith(
                          color: _messageIsError ? theme.colorScheme.error : AppColors.success,
                        ),
                      ),
                    ),
                  const SizedBox(height: AppSpacing.md),
                  Expanded(
                    child: Card(
                      child: _lines.isEmpty
                          ? Center(
                              child: Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(Icons.qr_code_scanner, size: 72, color: theme.disabledColor),
                                  const SizedBox(height: AppSpacing.md),
                                  Text(t.scanToStart, style: theme.textTheme.titleMedium),
                                ],
                              ),
                            )
                          : ListView.separated(
                              itemCount: _lines.length,
                              separatorBuilder: (_, __) => const Divider(height: 1),
                              itemBuilder: (context, index) {
                                final line = _lines[index];
                                final selected = index == _selected;
                                return Material(
                                  color: selected ? theme.colorScheme.primaryContainer : Colors.transparent,
                                  child: InkWell(
                                    onTap: () {
                                      setState(() => _selected = index);
                                      _focusScan();
                                    },
                                    child: Padding(
                                      padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md, vertical: AppSpacing.sm),
                                      child: Row(
                                        children: [
                                          SizedBox(width: 32, child: Text('${index + 1}', style: theme.textTheme.bodySmall)),
                                          Expanded(
                                            child: Column(
                                              crossAxisAlignment: CrossAxisAlignment.start,
                                              children: [
                                                Text(line.item.displayName(language), style: theme.textTheme.titleMedium),
                                                Text(line.item.barcode ?? line.item.code, style: theme.textTheme.bodySmall),
                                              ],
                                            ),
                                          ),
                                          IconButton(
                                            icon: const Icon(Icons.remove_circle_outline),
                                            onPressed: line.quantity > 1 ? () => setState(() => line.quantity -= 1) : null,
                                          ),
                                          SizedBox(
                                            width: 56,
                                            child: Text(
                                              '${formatQuantity(line.quantity, locale: locale)}${_unitSuffix(line.item)}',
                                              textAlign: TextAlign.center,
                                              style: theme.textTheme.titleMedium,
                                            ),
                                          ),
                                          IconButton(
                                            icon: const Icon(Icons.add_circle_outline),
                                            onPressed: () => setState(() => line.quantity += 1),
                                          ),
                                          SizedBox(
                                            width: 120,
                                            child: Text(money(line.item.salePrice), textAlign: TextAlign.end),
                                          ),
                                          SizedBox(
                                            width: 140,
                                            child: Text(
                                              money(line.total),
                                              textAlign: TextAlign.end,
                                              style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.bold),
                                            ),
                                          ),
                                          IconButton(
                                            icon: const Icon(Icons.delete_outline),
                                            onPressed: () {
                                              setState(() {
                                                _lines.removeAt(index);
                                                _selected = min(_selected, _lines.length - 1);
                                              });
                                              _focusScan();
                                            },
                                          ),
                                        ],
                                      ),
                                    ),
                                  ),
                                );
                              },
                            ),
                    ),
                  ),
                  const SizedBox(height: AppSpacing.sm),
                  Text(t.shortcutsHint, style: theme.textTheme.bodySmall, textAlign: TextAlign.center),
                ],
              ),
            ),
            const SizedBox(width: AppSpacing.md),
            // --------------------------------------------------------------- totals
            SizedBox(
              width: 380,
              child: Card(
                child: Padding(
                  padding: const EdgeInsets.all(AppSpacing.lg),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      TextField(
                        controller: _phone,
                        focusNode: _phoneFocus,
                        style: theme.textTheme.titleLarge,
                        keyboardType: TextInputType.phone,
                        inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9+ ]')), LengthLimitingTextInputFormatter(16)],
                        decoration: InputDecoration(
                          labelText: '${t.customerMobile} (F3)',
                          hintText: t.customerMobileHint,
                          prefixIcon: const Icon(Icons.phone_iphone),
                          border: const OutlineInputBorder(),
                          errorText: _customerMissing ? t.customerNotFound : null,
                        ),
                        onChanged: (value) => _onPhoneChanged(value),
                        onSubmitted: (value) => _onPhoneChanged(value, submitted: true),
                      ),
                      if (_customer != null)
                        ListTile(
                          contentPadding: EdgeInsets.zero,
                          leading: const Icon(Icons.verified_user, color: AppColors.success),
                          title: Text(_customer!.name, style: theme.textTheme.titleMedium),
                          subtitle: Text(_customer!.phone),
                        )
                      else if (_customerMissing)
                        Align(
                          alignment: AlignmentDirectional.centerStart,
                          child: TextButton.icon(
                            onPressed: _addCustomer,
                            icon: const Icon(Icons.person_add_alt_1_outlined),
                            label: Text(t.addCustomer),
                          ),
                        ),
                      const Divider(height: AppSpacing.lg),
                      _TotalRow(label: '${t.items}: ${_lines.length}', value: ''),
                      _TotalRow(label: t.subtotal, value: money(_subtotal)),
                      _TotalRow(label: '${t.discount} (F8)', value: money(_discount)),
                      const Divider(height: AppSpacing.xl),
                      Text(t.total, style: theme.textTheme.titleMedium),
                      Text(
                        money(_total),
                        style: theme.textTheme.displayMedium?.copyWith(fontWeight: FontWeight.bold),
                        textAlign: TextAlign.end,
                      ),
                      const SizedBox(height: AppSpacing.md),
                      SegmentedButton<String>(
                        segments: [
                          ButtonSegment(value: 'Cash', icon: const Icon(Icons.payments_outlined), label: Text(t.cashIncome)),
                          ButtonSegment(value: 'Transfer', icon: const Icon(Icons.account_balance_outlined), label: Text(t.transferIncome)),
                        ],
                        selected: {_method},
                        onSelectionChanged: (value) => setState(() => _method = value.first),
                      ),
                      const SizedBox(height: AppSpacing.md),
                      if (_method == 'Cash') ...[
                        TextField(
                          controller: _tendered,
                          focusNode: _tenderedFocus,
                          style: theme.textTheme.headlineSmall,
                          keyboardType: const TextInputType.numberWithOptions(decimal: true),
                          inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.]'))],
                          decoration: InputDecoration(
                            labelText: '${t.amountTendered} (F12)',
                            border: const OutlineInputBorder(),
                          ),
                          onChanged: (_) => setState(() {}),
                          onSubmitted: (_) => _pay(),
                        ),
                        const SizedBox(height: AppSpacing.md),
                        _TotalRow(
                          label: t.changeDue,
                          value: change == null ? '—' : money(change),
                          valueColor: change != null && change.isNegative ? theme.colorScheme.error : AppColors.success,
                          large: true,
                        ),
                      ] else
                        TextField(
                          controller: _transferRef,
                          focusNode: _tenderedFocus,
                          decoration: InputDecoration(
                            labelText: '${t.transferReference} (F12)',
                            prefixIcon: const Icon(Icons.account_balance_outlined),
                            border: const OutlineInputBorder(),
                          ),
                          onSubmitted: (_) => _pay(),
                        ),
                      const SizedBox(height: AppSpacing.lg),
                      SizedBox(
                        height: 64,
                        child: FilledButton.icon(
                          onPressed: _lines.isEmpty || _busy ? null : _pay,
                          icon: _busy
                              ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2))
                              : const Icon(Icons.payments_outlined, size: 28),
                          label: Text('${t.pay} (F12)', style: theme.textTheme.titleLarge?.copyWith(color: theme.colorScheme.onPrimary)),
                        ),
                      ),
                      const SizedBox(height: AppSpacing.sm),
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: _lines.isEmpty ? null : _hold,
                              icon: const Icon(Icons.pause_circle_outline),
                              label: Text('${t.holdSale} (F9)'),
                            ),
                          ),
                          const SizedBox(width: AppSpacing.sm),
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: _lines.isEmpty ? null : _clearByUser,
                              icon: const Icon(Icons.clear),
                              label: Text('${t.clearSale} (Esc)'),
                            ),
                          ),
                        ],
                      ),
                      if (_held.isNotEmpty) ...[
                        const SizedBox(height: AppSpacing.md),
                        Text(t.heldSales, style: theme.textTheme.titleSmall),
                        for (final (index, (cart, heldCustomer)) in _held.indexed)
                          ListTile(
                            dense: true,
                            leading: const Icon(Icons.pause),
                            title: Text('${cart.length} × ${cart.first.item.displayName(language)}${cart.length > 1 ? '…' : ''}'),
                            subtitle: heldCustomer == null ? null : Text(heldCustomer.phone),
                            trailing: TextButton(onPressed: () => _resume(index), child: Text(t.resume)),
                          ),
                      ],
                      const Spacer(),
                      Wrap(
                        spacing: AppSpacing.sm,
                        runSpacing: AppSpacing.sm,
                        children: [
                          TextButton.icon(
                            onPressed: _lastReceipt == null ? null : _reprint,
                            icon: const Icon(Icons.receipt_long_outlined),
                            label: Text(t.reprintLastReceipt),
                          ),
                          TextButton.icon(
                            onPressed: _openDrawer,
                            icon: const Icon(Icons.point_of_sale_outlined),
                            label: Text(t.openDrawer),
                          ),
                          if (!isCashier)
                          TextButton.icon(
                            onPressed: () => context.go(AppRoutes.sell),
                            icon: const Icon(Icons.person_search_outlined),
                            label: Text(t.sellOnCredit),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _TotalRow extends StatelessWidget {
  const _TotalRow({required this.label, required this.value, this.valueColor, this.large = false});

  final String label;
  final String value;
  final Color? valueColor;
  final bool large;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final style = large ? theme.textTheme.headlineSmall : theme.textTheme.titleMedium;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: AppSpacing.xs),
      child: Row(
        children: [
          Expanded(child: Text(label, style: style)),
          Text(value, style: style?.copyWith(color: valueColor, fontWeight: FontWeight.bold)),
        ],
      ),
    );
  }
}

/// Adds a customer from the till: the mobile number is already filled in, the cashier types the name.
class _NewCustomerDialog extends ConsumerStatefulWidget {
  const _NewCustomerDialog({required this.phone});

  final String phone;

  @override
  ConsumerState<_NewCustomerDialog> createState() => _NewCustomerDialogState();
}

class _NewCustomerDialogState extends ConsumerState<_NewCustomerDialog> {
  late final TextEditingController _phone = TextEditingController(text: widget.phone);
  final _name = TextEditingController();
  bool _saving = false;
  String? _error;

  @override
  void dispose() {
    _phone.dispose();
    _name.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    final t = AppLocalizations.of(context);
    final phone = normalizeMobile(_phone.text);
    if (phone == null) {
      setState(() => _error = t.phoneInvalid);
      return;
    }
    if (_name.text.trim().isEmpty) {
      setState(() => _error = t.fieldRequired);
      return;
    }
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      final client = await ref.read(clientsApiProvider).create(name: _name.text.trim(), phone: phone);
      if (mounted) Navigator.of(context).pop(client);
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
      title: Text(t.addCustomer),
      content: SizedBox(
        width: 420,
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (_error != null) ...[
              InlineErrorBanner(message: _error!),
              const SizedBox(height: AppSpacing.md),
            ],
            TextField(
              controller: _phone,
              keyboardType: TextInputType.phone,
              inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9+ ]')), LengthLimitingTextInputFormatter(16)],
              decoration: InputDecoration(labelText: t.customerMobile, helperText: t.customerMobileHint),
            ),
            const SizedBox(height: AppSpacing.md),
            TextField(
              controller: _name,
              autofocus: true,
              decoration: InputDecoration(labelText: t.clientName),
              onSubmitted: (_) => _save(),
            ),
          ],
        ),
      ),
      actions: [
        TextButton(onPressed: _saving ? null : () => Navigator.of(context).pop(), child: Text(t.cancel)),
        FilledButton(onPressed: _saving ? null : _save, child: Text(t.save)),
      ],
    );
  }
}

/// F6 item finder: results update while typing (name, code or barcode); Up/Down and Enter pick an item.
/// Meant for items that have no barcode (cut cable, loose goods) or whose label is missing.
class _ItemFinderDialog extends ConsumerStatefulWidget {
  const _ItemFinderDialog();

  @override
  ConsumerState<_ItemFinderDialog> createState() => _ItemFinderDialogState();
}

class _ItemFinderDialogState extends ConsumerState<_ItemFinderDialog> {
  final _query = TextEditingController();
  List<StockItem> _items = const [];
  int _highlight = 0;
  int _request = 0;

  @override
  void initState() {
    super.initState();
    _search('');
  }

  @override
  void dispose() {
    _query.dispose();
    super.dispose();
  }

  Future<void> _search(String text) async {
    final request = ++_request;
    await Future<void>.delayed(const Duration(milliseconds: 150));
    if (request != _request) return; // a newer keystroke superseded this one
    try {
      final page = await ref.read(stockApiProvider).listItems(search: text, pageSize: 30);
      if (!mounted || request != _request) return;
      setState(() {
        _items = page.items;
        _highlight = 0;
      });
    } on ApiException {
      // Keep the previous results; the cashier can retype.
    }
  }

  void _move(int delta) {
    if (_items.isEmpty) return;
    setState(() => _highlight = (_highlight + delta).clamp(0, _items.length - 1));
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context);
    final language = ref.watch(activeLanguageCodeProvider);
    final locale = contextLocale(context);

    return CallbackShortcuts(
      bindings: {
        const SingleActivator(LogicalKeyboardKey.arrowDown): () => _move(1),
        const SingleActivator(LogicalKeyboardKey.arrowUp): () => _move(-1),
      },
      child: AlertDialog(
        title: Text(t.findItem),
        content: SizedBox(
          width: 620,
          height: 460,
          child: Column(
            children: [
              TextField(
                controller: _query,
                autofocus: true,
                decoration: InputDecoration(prefixIcon: const Icon(Icons.search), hintText: t.findItemHint),
                onChanged: _search,
                onSubmitted: (_) {
                  if (_items.isNotEmpty) Navigator.of(context).pop(_items[_highlight]);
                },
              ),
              const SizedBox(height: AppSpacing.sm),
              Expanded(
                child: ListView.builder(
                  itemCount: _items.length,
                  itemBuilder: (context, index) {
                    final item = _items[index];
                    final perMeter = item.unit == 'm' ? ' / ${t.meterShort}' : '';
                    return ListTile(
                      selected: index == _highlight,
                      selectedTileColor: Theme.of(context).colorScheme.primaryContainer,
                      title: Text(item.displayName(language)),
                      subtitle: Text('${item.code}${item.barcode == null ? '' : '  ·  ${item.barcode}'}'),
                      trailing: Text('${formatMoney(item.salePrice, locale: locale, symbol: 'EGP')}$perMeter'),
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
      ),
    );
  }
}
