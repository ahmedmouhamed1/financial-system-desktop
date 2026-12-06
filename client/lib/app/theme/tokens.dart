import 'package:flutter/material.dart';

/// Design tokens from Section 13 / 14.2. No screen may use a literal colour.
class AppColors {
  const AppColors._();

  static const primary = Color(0xFF1F5EFF);
  static const primaryDark = Color(0xFF1648C7);
  static const success = Color(0xFF16A34A);
  static const warning = Color(0xFFF59E0B);
  static const danger = Color(0xFFDC2626);
  static const bgLight = Color(0xFFF5F7FB);
  static const surfaceLight = Color(0xFFFFFFFF);
  static const borderLight = Color(0xFFE2E8F0);
  static const textLight = Color(0xFF0F172A);
  static const textMutedLight = Color(0xFF64748B);
  static const bgDark = Color(0xFF0B1220);
  static const surfaceDark = Color(0xFF111A2E);
  static const borderDark = Color(0xFF24304A);
  static const textDark = Color(0xFFE5E7EB);
  static const textMutedDark = Color(0xFF94A3B8);
}

/// 8-point spacing grid and the two corner radii from the design system.
class AppSpacing {
  const AppSpacing._();

  static const double xs = 4;
  static const double sm = 8;
  static const double md = 16;
  static const double lg = 24;
  static const double xl = 32;

  static const double radiusInput = 8;
  static const double radiusCard = 12;

  static const double sidebarWidth = 260;
  static const double minWindowWidth = 1100;
  static const double minWindowHeight = 700;
}

/// Type scale 28 / 22 / 18 / 16 / 14 / 12.
class AppType {
  const AppType._();

  static const double h1 = 28;
  static const double h2 = 22;
  static const double h3 = 18;
  static const double body = 16;
  static const double bodySmall = 14;
  static const double caption = 12;
}

/// Font families: Inter for English, IBM Plex Sans Arabic for Arabic (Section 9.1).
class AppFonts {
  const AppFonts._();

  static const english = 'Inter';
  static const arabic = 'IBMPlexSansArabic';

  static String forLocale(Locale locale) => locale.languageCode == 'ar' ? arabic : english;
}
