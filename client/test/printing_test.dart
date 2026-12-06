import 'package:barcode/barcode.dart';
import 'package:finance_workspace/core/barcode/barcode_painter.dart';
import 'package:finance_workspace/core/printing/print_renderers.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Barcode symbology', () {
    test('valid retail codes use their GS1 symbology', () {
      expect(symbologyFor('5901234123457').name, Barcode.ean13().name);
      expect(symbologyFor('96385074').name, Barcode.ean8().name);
      expect(symbologyFor('036000291452').name, Barcode.upcA().name);
    });

    test('item codes and bad check digits fall back to Code 128', () {
      expect(symbologyFor('A-1024').name, Barcode.code128().name);
      expect(symbologyFor('5901234123458').name, Barcode.code128().name);
    });
  });

  group('Print renderers', () {
    testWidgets('a 40 x 30 mm label at 203 dpi is 320 x 240 dots', (tester) async {
      final page = await tester.runAsync(() => PrintRenderers.label(
            const LabelData(name: 'زيت محرك', barcodeValue: '2000000000015', priceText: '150.00', rtl: true),
            widthMm: 40,
            heightMm: 30,
            dpi: 203,
          ));
      expect(page!.width, 320);
      expect(page.height, 240);
      expect(page.rgba.length, 320 * 240 * 4);
      // Something black was drawn (bars and text).
      var dark = 0;
      for (var i = 0; i < page.rgba.length; i += 4) {
        if (page.rgba[i] < 100) dark++;
      }
      expect(dark, greaterThan(1000));
    });

    testWidgets('a 58 mm receipt is 48 mm wide and grows with its lines', (tester) async {
      ReceiptData receipt(int lines) => ReceiptData(
            shopName: 'Shop',
            shopPhone: '0100',
            number: 'Receipt SL-000001',
            dateText: '2026-11-27 19:00',
            rtl: false,
            lines: [
              for (var i = 0; i < lines; i++)
                ReceiptLine(name: 'Item $i', quantityText: '1', unitPriceText: '10.00', totalText: '10.00'),
            ],
            totals: const [('Subtotal', '10.00')],
            grandTotalText: '10.00',
            footer: 'Thank you',
          );

      final short = await tester.runAsync(() => PrintRenderers.receipt(receipt(1), paperWidthMm: 58, dpi: 203));
      final long = await tester.runAsync(() => PrintRenderers.receipt(receipt(10), paperWidthMm: 58, dpi: 203));
      expect(short!.width, (48 * 203 / 25.4).round());
      expect(long!.height, greaterThan(short.height));
    });
  });
}
