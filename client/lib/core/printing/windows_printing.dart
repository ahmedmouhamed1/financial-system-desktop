import 'dart:ffi';
import 'dart:io';
import 'dart:typed_data';

import 'package:ffi/ffi.dart';
import 'package:win32/win32.dart';

/// Thin layer over the Windows print spooler. Works with any installed printer driver, fully offline.
///
/// * [printBitmap] draws a black-and-white bitmap through GDI. Labels and receipts are rendered by
///   Flutter first, so Arabic text, RTL and barcodes print exactly as on screen, whatever the printer's
///   built-in fonts are.
/// * [sendRaw] passes bytes straight to the printer (used for the ESC/POS cash-drawer pulse).
class WindowsPrinting {
  const WindowsPrinting._();

  /// Installed printers (local and network connections), by Windows name.
  static List<String> listPrinters() {
    if (!Platform.isWindows) return const [];
    final needed = calloc<Uint32>();
    final returned = calloc<Uint32>();
    try {
      const flags = PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS;
      EnumPrinters(flags, nullptr, 4, nullptr, 0, needed, returned);
      if (needed.value == 0) return const [];
      final buffer = calloc<Uint8>(needed.value);
      try {
        if (EnumPrinters(flags, nullptr, 4, buffer, needed.value, needed, returned) == 0) return const [];
        final infos = buffer.cast<PRINTER_INFO_4>();
        return [
          for (var i = 0; i < returned.value; i++) (infos + i).ref.pPrinterName.toDartString(),
        ];
      } finally {
        calloc.free(buffer);
      }
    } finally {
      calloc
        ..free(needed)
        ..free(returned);
    }
  }

  static String? defaultPrinter() {
    if (!Platform.isWindows) return null;
    final size = calloc<Uint32>()..value = 512;
    final name = wsalloc(512);
    try {
      return GetDefaultPrinter(name, size) != 0 ? name.toDartString() : null;
    } finally {
      calloc.free(size);
      free(name);
    }
  }

  /// Dots per inch the printer reports, so content can be rendered at the native resolution.
  static int printerDpi(String printerName) {
    final device = printerName.toNativeUtf16();
    try {
      final hdc = CreateDC(nullptr, device, nullptr, nullptr);
      if (hdc == 0) throw PrintException('Printer "$printerName" is not available.');
      try {
        return GetDeviceCaps(hdc, LOGPIXELSX);
      } finally {
        DeleteDC(hdc);
      }
    } finally {
      free(device);
    }
  }

  /// Prints one page per bitmap. [pixels] are top-down RGBA rows of [width] x [height]; the page size is
  /// requested as [pageWidthMm] x [pageHeightMm] (drivers for roll printers may use their own length).
  static void printBitmaps({
    required String printerName,
    required String documentName,
    required List<({Uint8List rgba, int width, int height})> pages,
    required double pageWidthMm,
    required double pageHeightMm,
  }) {
    final device = printerName.toNativeUtf16();
    Pointer<DEVMODE> devMode = nullptr;
    try {
      devMode = _devModeWithPaper(device, pageWidthMm, pageHeightMm);
      final hdc = CreateDC(nullptr, device, nullptr, devMode);
      if (hdc == 0) throw PrintException('Printer "$printerName" is not available.');
      try {
        _withDocument(hdc, documentName, () {
          final printableWidth = GetDeviceCaps(hdc, HORZRES);
          for (final page in pages) {
            if (_startPage(hdc) <= 0) throw PrintException('The printer refused the page.');
            final bitmap = _toMonochromeBgra(page.rgba, page.width, page.height);
            final info = calloc<BITMAPINFO>();
            try {
              info.ref.bmiHeader
                ..biSize = sizeOf<BITMAPINFOHEADER>()
                ..biWidth = page.width
                ..biHeight = -page.height // negative: top-down rows
                ..biPlanes = 1
                ..biBitCount = 32
                ..biCompression = BI_RGB;
              // Draw 1:1 when the bitmap was rendered at printer resolution; shrink only if it is wider
              // than the printable area.
              final scale = page.width > printableWidth ? printableWidth / page.width : 1.0;
              StretchDIBits(
                hdc,
                0,
                0,
                (page.width * scale).round(),
                (page.height * scale).round(),
                0,
                0,
                page.width,
                page.height,
                bitmap,
                info,
                DIB_RGB_COLORS,
                SRCCOPY,
              );
            } finally {
              calloc.free(info);
              calloc.free(bitmap);
            }
            if (_endPage(hdc) <= 0) throw PrintException('The printer did not accept the page.');
          }
        });
      } finally {
        DeleteDC(hdc);
      }
    } finally {
      free(device);
      if (devMode != nullptr) calloc.free(devMode);
    }
  }

  /// Sends raw bytes (ESC/POS) to the printer, bypassing the driver's rendering.
  static void sendRaw(String printerName, List<int> bytes, {String documentName = 'Raw'}) {
    final name = printerName.toNativeUtf16();
    final handle = calloc<IntPtr>();
    final docName = documentName.toNativeUtf16();
    final dataType = 'RAW'.toNativeUtf16();
    final info = calloc<DOC_INFO_1>()
      ..ref.pDocName = docName
      ..ref.pOutputFile = nullptr
      ..ref.pDatatype = dataType;
    final data = calloc<Uint8>(bytes.length);
    final written = calloc<Uint32>();
    try {
      data.asTypedList(bytes.length).setAll(0, bytes);
      if (OpenPrinter(name, handle, nullptr) == 0) {
        throw PrintException('Printer "$printerName" is not available.');
      }
      try {
        if (StartDocPrinter(handle.value, 1, info) == 0) throw PrintException('Could not start the print job.');
        StartPagePrinter(handle.value);
        WritePrinter(handle.value, data, bytes.length, written);
        EndPagePrinter(handle.value);
        EndDocPrinter(handle.value);
      } finally {
        ClosePrinter(handle.value);
      }
    } finally {
      free(name);
      free(docName);
      free(dataType);
      calloc
        ..free(handle)
        ..free(info)
        ..free(data)
        ..free(written);
    }
  }

  /// ESC p m t1 t2: pulse the cash-drawer kick-out connector (pin 2, 50 ms on, 500 ms off).
  static const List<int> openDrawerCommand = [0x1B, 0x70, 0x00, 0x19, 0xFA];

  // -------------------------------------------------------------------------------------------- internals

  /// Asks the driver for its default DEVMODE and requests a custom paper size (tenths of a millimetre).
  static Pointer<DEVMODE> _devModeWithPaper(Pointer<Utf16> device, double widthMm, double heightMm) {
    final handle = calloc<IntPtr>();
    try {
      if (OpenPrinter(device, handle, nullptr) == 0) return nullptr;
      try {
        final size = DocumentProperties(NULL, handle.value, device, nullptr, nullptr, 0);
        if (size <= 0) return nullptr;
        final devMode = calloc<Uint8>(size).cast<DEVMODE>();
        if (DocumentProperties(NULL, handle.value, device, devMode, nullptr, DM_OUT_BUFFER) < 0) {
          calloc.free(devMode);
          return nullptr;
        }
        devMode.ref
          ..dmPaperSize = 0 // custom size
          ..dmPaperWidth = (widthMm * 10).round()
          ..dmPaperLength = (heightMm * 10).round()
          ..dmFields = devMode.ref.dmFields | DM_PAPERSIZE | DM_PAPERWIDTH | DM_PAPERLENGTH;
        // Let the driver validate/merge the change; ignore failure and print with what it accepted.
        DocumentProperties(NULL, handle.value, device, devMode, devMode, DM_IN_BUFFER | DM_OUT_BUFFER);
        return devMode;
      } finally {
        ClosePrinter(handle.value);
      }
    } finally {
      calloc.free(handle);
    }
  }

  /// Thermal printers have no grey: threshold to pure black/white so text and bars stay sharp.
  static Pointer<Uint8> _toMonochromeBgra(Uint8List rgba, int width, int height) {
    final length = width * height * 4;
    final out = calloc<Uint8>(length);
    final view = out.asTypedList(length);
    for (var i = 0; i < length; i += 4) {
      final alpha = rgba[i + 3] / 255.0;
      // Composite on white, then compute luminance.
      final r = rgba[i] * alpha + 255 * (1 - alpha);
      final g = rgba[i + 1] * alpha + 255 * (1 - alpha);
      final b = rgba[i + 2] * alpha + 255 * (1 - alpha);
      final luma = 0.299 * r + 0.587 * g + 0.114 * b;
      final v = luma < 160 ? 0 : 255;
      view[i] = v;
      view[i + 1] = v;
      view[i + 2] = v;
      view[i + 3] = 0;
    }
    return out;
  }

  static void _withDocument(int hdc, String name, void Function() body) {
    final docName = name.toNativeUtf16();
    final info = calloc<_DOCINFOW>()
      ..ref.cbSize = sizeOf<_DOCINFOW>()
      ..ref.lpszDocName = docName
      ..ref.lpszOutput = nullptr
      ..ref.lpszDatatype = nullptr
      ..ref.fwType = 0;
    try {
      if (_startDoc(hdc, info) <= 0) throw PrintException('Could not start the print job.');
      try {
        body();
        _endDoc(hdc);
      } on Object {
        _abortDoc(hdc);
        rethrow;
      }
    } finally {
      free(docName);
      calloc.free(info);
    }
  }
}

class PrintException implements Exception {
  PrintException(this.message);

  final String message;

  @override
  String toString() => message;
}

// StartDoc/StartPage/EndPage/EndDoc are not bound by package:win32, so they are looked up here.
final class _DOCINFOW extends Struct {
  @Int32()
  external int cbSize;
  external Pointer<Utf16> lpszDocName;
  external Pointer<Utf16> lpszOutput;
  external Pointer<Utf16> lpszDatatype;
  @Uint32()
  external int fwType;
}

final _gdi = DynamicLibrary.open('gdi32.dll');
final _startDoc = _gdi.lookupFunction<Int32 Function(IntPtr, Pointer<_DOCINFOW>), int Function(int, Pointer<_DOCINFOW>)>('StartDocW');
final _startPage = _gdi.lookupFunction<Int32 Function(IntPtr), int Function(int)>('StartPage');
final _endPage = _gdi.lookupFunction<Int32 Function(IntPtr), int Function(int)>('EndPage');
final _endDoc = _gdi.lookupFunction<Int32 Function(IntPtr), int Function(int)>('EndDoc');
final _abortDoc = _gdi.lookupFunction<Int32 Function(IntPtr), int Function(int)>('AbortDoc');
