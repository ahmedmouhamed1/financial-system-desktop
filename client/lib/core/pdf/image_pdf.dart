import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

/// Writes a one-page PDF that holds a single greyscale image.
///
/// Receipts and invoices are drawn by Flutter (exact Arabic shaping and RTL, the same layout as the printed
/// receipt), then stored as a PDF without any extra package or font file: fully offline. The page size
/// matches the image ([dpi] converts pixels to PDF points).
Uint8List imagePdf({required Uint8List rgba, required int width, required int height, required int dpi}) {
  // Greyscale, composited on white.
  final grey = Uint8List(width * height);
  for (var i = 0, p = 0; p < grey.length; i += 4, p++) {
    final a = rgba[i + 3] / 255.0;
    final r = rgba[i] * a + 255 * (1 - a);
    final g = rgba[i + 1] * a + 255 * (1 - a);
    final b = rgba[i + 2] * a + 255 * (1 - a);
    grey[p] = (0.299 * r + 0.587 * g + 0.114 * b).round().clamp(0, 255);
  }
  final imageData = ZLibEncoder(level: 9).convert(grey);

  final pageWidth = width * 72 / dpi;
  final pageHeight = height * 72 / dpi;
  final content = ascii.encode('q ${_n(pageWidth)} 0 0 ${_n(pageHeight)} 0 0 cm /Im0 Do Q');

  final out = BytesBuilder();
  final offsets = <int>[];
  void write(String text) => out.add(latin1.encode(text));
  void object(int id, String header, [List<int>? stream]) {
    offsets.add(out.length);
    write('$id 0 obj\n$header');
    if (stream != null) {
      write('\nstream\n');
      out.add(stream);
      write('\nendstream');
    }
    write('\nendobj\n');
  }

  out.add(const [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A]); // %PDF-1.4
  out.add(const [0x25, 0xE2, 0xE3, 0xCF, 0xD3, 0x0A]); // binary marker
  object(1, '<< /Type /Catalog /Pages 2 0 R >>');
  object(2, '<< /Type /Pages /Kids [3 0 R] /Count 1 >>');
  object(3, '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${_n(pageWidth)} ${_n(pageHeight)}] '
      '/Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>');
  object(4, '<< /Type /XObject /Subtype /Image /Width $width /Height $height /ColorSpace /DeviceGray '
      '/BitsPerComponent 8 /Filter /FlateDecode /Length ${imageData.length} >>', imageData);
  object(5, '<< /Length ${content.length} >>', content);

  final xref = out.length;
  write('xref\n0 ${offsets.length + 1}\n0000000000 65535 f \n');
  for (final offset in offsets) {
    write('${offset.toString().padLeft(10, '0')} 00000 n \n');
  }
  write('trailer\n<< /Size ${offsets.length + 1} /Root 1 0 R >>\nstartxref\n$xref\n%%EOF\n');
  return out.toBytes();
}

String _n(double value) => value.toStringAsFixed(2);
