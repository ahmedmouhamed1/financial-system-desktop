import 'dart:convert';
import 'dart:typed_data';

import 'package:finance_workspace/core/pdf/image_pdf.dart';
import 'package:finance_workspace/core/printing/document_archive.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('writes a well-formed one-page PDF sized to the image', () {
    const width = 10, height = 20;
    final rgba = Uint8List(width * height * 4)..fillRange(0, width * height * 4, 255);
    final bytes = imagePdf(rgba: rgba, width: width, height: height, dpi: 72);
    final text = latin1.decode(bytes);

    expect(text.startsWith('%PDF-1.4'), isTrue);
    expect(text.trimRight().endsWith('%%EOF'), isTrue);
    expect(text, contains('/MediaBox [0 0 10.00 20.00]'));
    expect(text, contains('/Width 10 /Height 20'));

    // The xref offset points at the xref table.
    final start = int.parse(RegExp(r'startxref\n(\d+)').firstMatch(text)!.group(1)!);
    expect(text.substring(start, start + 4), 'xref');
  });

  test('serial numbers become safe file names', () {
    expect(DocumentArchive.safeFileName('SL-000123'), 'SL-000123');
    expect(DocumentArchive.safeFileName('PY/0001 x'), 'PY_0001_x');
  });
}
