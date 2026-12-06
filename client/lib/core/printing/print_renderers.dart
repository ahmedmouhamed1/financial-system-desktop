import 'dart:typed_data';
import 'dart:ui' as ui;

import 'package:flutter/material.dart';

import '../barcode/barcode_painter.dart';

/// A rendered page ready for [WindowsPrinting.printBitmaps].
typedef RenderedPage = ({Uint8List rgba, int width, int height});

/// Content of one shelf/product label.
class LabelData {
  const LabelData({required this.name, required this.barcodeValue, required this.priceText, this.rtl = false});

  final String name;
  final String barcodeValue;
  final String priceText;
  final bool rtl;
}

/// One printed receipt line.
class ReceiptLine {
  const ReceiptLine({required this.name, required this.quantityText, required this.unitPriceText, required this.totalText});

  final String name;
  final String quantityText;
  final String unitPriceText;
  final String totalText;
}

class ReceiptData {
  const ReceiptData({
    required this.shopName,
    required this.shopPhone,
    required this.number,
    required this.dateText,
    required this.lines,
    required this.totals,
    required this.footer,
    required this.rtl,
    this.grandTotalLabel = 'TOTAL',
    this.grandTotalText = '',
  });

  final String shopName;
  final String shopPhone;
  final String number;
  final String dateText;
  final List<ReceiptLine> lines;

  /// Label/value rows under the items (subtotal, discount, paid, change...).
  final List<(String, String)> totals;
  final String grandTotalLabel;
  final String grandTotalText;
  final String footer;
  final bool rtl;
}

/// Draws labels and receipts with Flutter's own text engine (correct Arabic shaping and RTL) at the
/// printer's native resolution. Units are millimetres; [dpi] comes from the printer driver.
class PrintRenderers {
  const PrintRenderers._();

  static Future<RenderedPage> label(
    LabelData data, {
    required double widthMm,
    required double heightMm,
    required int dpi,
    bool showName = true,
    bool showPrice = true,
  }) async {
    final pxPerMm = dpi / 25.4;
    final width = (widthMm * pxPerMm).round();
    final height = (heightMm * pxPerMm).round();
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder)..drawRect(Rect.fromLTWH(0, 0, width.toDouble(), height.toDouble()), Paint()..color = Colors.white);

    final margin = 1.5 * pxPerMm;
    final inner = width - 2 * margin;
    final direction = data.rtl ? TextDirection.rtl : TextDirection.ltr;
    var y = margin;

    if (showName && data.name.isNotEmpty) {
      y += _text(canvas, data.name, margin, y, inner,
          TextStyle(fontSize: 2.8 * pxPerMm, fontWeight: FontWeight.w600, color: Colors.black),
          align: TextAlign.center, direction: direction, maxLines: 2);
      y += 0.5 * pxPerMm;
    }

    final priceHeight = showPrice ? 4.2 * pxPerMm : 0.0;
    final digitsHeight = 2.6 * pxPerMm;
    final barsHeight = (height - margin - y - digitsHeight - priceHeight).clamp(4 * pxPerMm, 20 * pxPerMm);
    // A small quiet zone on both sides keeps scanners happy.
    final quiet = 2 * pxPerMm;
    paintBarcode(canvas, Rect.fromLTWH(margin + quiet, y, inner - 2 * quiet, barsHeight), data.barcodeValue);
    y += barsHeight;
    y += _text(canvas, data.barcodeValue, margin, y, inner,
        TextStyle(fontSize: 2.3 * pxPerMm, color: Colors.black, letterSpacing: 0.3 * pxPerMm),
        align: TextAlign.center, direction: TextDirection.ltr, maxLines: 1);

    if (showPrice && data.priceText.isNotEmpty) {
      _text(canvas, data.priceText, margin, y, inner,
          TextStyle(fontSize: 3.6 * pxPerMm, fontWeight: FontWeight.bold, color: Colors.black),
          align: TextAlign.center, direction: direction, maxLines: 1);
    }

    return _finish(recorder, width, height);
  }

  static Future<RenderedPage> receipt(ReceiptData data, {required double paperWidthMm, required int dpi}) async {
    final pxPerMm = dpi / 25.4;
    // Printable width of common roll printers: 48 mm on 58 mm paper, 72 mm on 80 mm paper.
    final contentMm = paperWidthMm >= 80 ? 72.0 : (paperWidthMm <= 58 ? 48.0 : paperWidthMm - 8);
    final width = (contentMm * pxPerMm).round();
    final direction = data.rtl ? TextDirection.rtl : TextDirection.ltr;
    final w = width.toDouble();

    final base = TextStyle(fontSize: 2.9 * pxPerMm, color: Colors.black, height: 1.25);
    final bold = base.copyWith(fontWeight: FontWeight.bold);
    final big = base.copyWith(fontSize: 4.6 * pxPerMm, fontWeight: FontWeight.bold);
    // The brand ("Top Electric") is the largest, boldest line, centred at the top.
    final brand = base.copyWith(fontSize: 6.2 * pxPerMm, fontWeight: FontWeight.w900, letterSpacing: 0.2 * pxPerMm);

    // First pass on a throwaway canvas to measure the height, second pass to draw.
    double layout(Canvas canvas) {
      var y = 0.0;
      if (data.shopName.isNotEmpty) {
        y += _text(canvas, data.shopName, 0, y, w, brand, align: TextAlign.center, direction: TextDirection.ltr, maxLines: 2);
      }
      if (data.shopPhone.isNotEmpty) {
        y += _text(canvas, data.shopPhone, 0, y, w, base, align: TextAlign.center, direction: TextDirection.ltr);
      }
      y += 1 * pxPerMm;
      y += _text(canvas, data.number, 0, y, w, bold, align: TextAlign.center, direction: TextDirection.ltr);
      y += _text(canvas, data.dateText, 0, y, w, base, align: TextAlign.center, direction: direction);
      y += _rule(canvas, y, w, pxPerMm);

      for (final line in data.lines) {
        y += _text(canvas, line.name, 0, y, w, bold, direction: direction, maxLines: 2);
        y += _row(canvas, '${line.quantityText} x ${line.unitPriceText}', line.totalText, y, w, base, direction);
      }

      y += _rule(canvas, y, w, pxPerMm);
      for (final (label, value) in data.totals) {
        y += _row(canvas, label, value, y, w, base, direction);
      }
      if (data.grandTotalText.isNotEmpty) {
        y += 0.5 * pxPerMm;
        y += _row(canvas, data.grandTotalLabel, data.grandTotalText, y, w, big, direction);
      }
      y += _rule(canvas, y, w, pxPerMm);
      if (data.footer.isNotEmpty) {
        y += _text(canvas, data.footer, 0, y, w, base, align: TextAlign.center, direction: direction, maxLines: 4);
      }
      // Feed so the tear bar does not cut the last line.
      return y + 8 * pxPerMm;
    }

    final measured = layout(Canvas(ui.PictureRecorder()));
    final height = measured.ceil();
    final recorder = ui.PictureRecorder();
    final canvas = Canvas(recorder)..drawRect(Rect.fromLTWH(0, 0, w, height.toDouble()), Paint()..color = Colors.white);
    layout(canvas);
    return _finish(recorder, width, height);
  }

  // ------------------------------------------------------------------------------------------- helpers

  static double _text(
    Canvas canvas,
    String text,
    double x,
    double y,
    double width,
    TextStyle style, {
    TextAlign align = TextAlign.start,
    TextDirection direction = TextDirection.ltr,
    int? maxLines,
  }) {
    final painter = TextPainter(
      text: TextSpan(text: text, style: style),
      textAlign: align,
      textDirection: direction,
      maxLines: maxLines,
      ellipsis: maxLines == null ? null : '…',
    )..layout(minWidth: width, maxWidth: width);
    painter.paint(canvas, Offset(x, y));
    return painter.height;
  }

  /// "label ........ value", mirrored for RTL.
  static double _row(Canvas canvas, String label, String value, double y, double width, TextStyle style, TextDirection direction) {
    final valuePainter = TextPainter(
      text: TextSpan(text: value, style: style),
      textDirection: TextDirection.ltr,
    )..layout(maxWidth: width * 0.6);
    final labelWidth = width - valuePainter.width - 8;
    final labelPainter = TextPainter(
      text: TextSpan(text: label, style: style),
      textDirection: direction,
      maxLines: 2,
      ellipsis: '…',
    )..layout(maxWidth: labelWidth < 20 ? 20 : labelWidth);

    final rtl = direction == TextDirection.rtl;
    labelPainter.paint(canvas, Offset(rtl ? width - labelPainter.width : 0, y));
    valuePainter.paint(canvas, Offset(rtl ? 0 : width - valuePainter.width, y));
    return labelPainter.height > valuePainter.height ? labelPainter.height : valuePainter.height;
  }

  static double _rule(Canvas canvas, double y, double width, double pxPerMm) {
    final paint = Paint()
      ..color = Colors.black
      ..strokeWidth = (0.25 * pxPerMm).clamp(1, 4);
    final dash = 1.2 * pxPerMm;
    final mid = y + pxPerMm;
    for (var x = 0.0; x < width; x += dash * 2) {
      canvas.drawLine(Offset(x, mid), Offset((x + dash).clamp(0, width), mid), paint);
    }
    return 2 * pxPerMm;
  }

  static Future<RenderedPage> _finish(ui.PictureRecorder recorder, int width, int height) async {
    final image = await recorder.endRecording().toImage(width, height);
    try {
      final bytes = await image.toByteData(format: ui.ImageByteFormat.rawRgba);
      return (rgba: bytes!.buffer.asUint8List(), width: width, height: height);
    } finally {
      image.dispose();
    }
  }
}
