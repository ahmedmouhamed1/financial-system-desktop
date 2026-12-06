import 'package:barcode/barcode.dart';
import 'package:flutter/material.dart';

/// Picks the symbology a scanner expects for a value: EAN-13 / EAN-8 / UPC-A for valid retail codes,
/// Code 128 for anything else (item codes such as "A-1024").
Barcode symbologyFor(String value) {
  final digitsOnly = RegExp(r'^\d+$').hasMatch(value);
  if (digitsOnly) {
    if (value.length == 13 && Barcode.ean13().isValid(value)) return Barcode.ean13();
    if (value.length == 8 && Barcode.ean8().isValid(value)) return Barcode.ean8();
    if (value.length == 12 && Barcode.upcA().isValid(value)) return Barcode.upcA();
  }
  return Barcode.code128();
}

/// Draws the bars of [value] inside [rect] (no human-readable text; callers draw it so it can use the
/// app's fonts). Bars are snapped to whole device pixels so thermal printers produce clean edges.
void paintBarcode(Canvas canvas, Rect rect, String value, {Color color = Colors.black}) {
  final barcode = symbologyFor(value);
  if (!barcode.isValid(value)) return;
  final paint = Paint()
    ..color = color
    ..isAntiAlias = false;
  for (final element in barcode.make(value, width: rect.width, height: rect.height)) {
    if (element is BarcodeBar && element.black) {
      final left = (rect.left + element.left).roundToDouble();
      final right = (rect.left + element.left + element.width).roundToDouble();
      canvas.drawRect(
        Rect.fromLTRB(left, rect.top + element.top, right, rect.top + element.top + element.height),
        paint,
      );
    }
  }
}

/// On-screen barcode preview (item detail, label preview).
class BarcodeView extends StatelessWidget {
  const BarcodeView({super.key, required this.value, this.height = 64, this.showText = true});

  final String value;
  final double height;
  final bool showText;

  @override
  Widget build(BuildContext context) {
    return Container(
      color: Colors.white,
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          SizedBox(
            height: height,
            width: double.infinity,
            child: CustomPaint(painter: _BarcodePainter(value)),
          ),
          if (showText) ...[
            const SizedBox(height: 4),
            Text(
              value,
              textDirection: TextDirection.ltr,
              style: const TextStyle(color: Colors.black, fontFeatures: [FontFeature.tabularFigures()], letterSpacing: 1.5),
            ),
          ],
        ],
      ),
    );
  }
}

class _BarcodePainter extends CustomPainter {
  _BarcodePainter(this.value);

  final String value;

  @override
  void paint(Canvas canvas, Size size) => paintBarcode(canvas, Offset.zero & size, value);

  @override
  bool shouldRepaint(_BarcodePainter oldDelegate) => oldDelegate.value != value;
}
