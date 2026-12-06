import 'package:flutter/material.dart';

import 'tokens.dart';

/// Builds the light or dark theme for the active locale (Section 14.2).
/// Everything derives from tokens, so screens never hard-code colours or radii.
ThemeData buildTheme({required Brightness brightness, required Locale locale}) {
  final dark = brightness == Brightness.dark;
  final font = AppFonts.forLocale(locale);

  final scheme = ColorScheme.fromSeed(
    seedColor: AppColors.primary,
    brightness: brightness,
  ).copyWith(
    primary: AppColors.primary,
    secondary: AppColors.primaryDark,
    error: AppColors.danger,
    surface: dark ? AppColors.surfaceDark : AppColors.surfaceLight,
  );

  final border = dark ? AppColors.borderDark : AppColors.borderLight;
  final text = dark ? AppColors.textDark : AppColors.textLight;

  return ThemeData(
    useMaterial3: true,
    brightness: brightness,
    colorScheme: scheme,
    fontFamily: font,
    scaffoldBackgroundColor: dark ? AppColors.bgDark : AppColors.bgLight,
    textTheme: TextTheme(
      headlineLarge: TextStyle(fontFamily: font, fontSize: AppType.h1, fontWeight: FontWeight.w600, color: text),
      headlineMedium: TextStyle(fontFamily: font, fontSize: AppType.h2, fontWeight: FontWeight.w600, color: text),
      titleLarge: TextStyle(fontFamily: font, fontSize: AppType.h3, fontWeight: FontWeight.w600, color: text),
      bodyLarge: TextStyle(fontFamily: font, fontSize: AppType.body, color: text),
      bodyMedium: TextStyle(fontFamily: font, fontSize: AppType.bodySmall, color: text),
      labelSmall: TextStyle(fontFamily: font, fontSize: AppType.caption, color: dark ? AppColors.textMutedDark : AppColors.textMutedLight),
    ),
    cardTheme: CardThemeData(
      elevation: 0,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(AppSpacing.radiusCard),
        side: BorderSide(color: border),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      isDense: true,
      border: OutlineInputBorder(borderRadius: BorderRadius.circular(AppSpacing.radiusInput)),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(AppSpacing.radiusInput),
        borderSide: BorderSide(color: border),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(AppSpacing.radiusInput),
        borderSide: const BorderSide(color: AppColors.primary, width: 1.5),
      ),
      contentPadding: const EdgeInsets.symmetric(horizontal: AppSpacing.md, vertical: 12),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(120, 44),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(AppSpacing.radiusInput)),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(120, 44),
        side: BorderSide(color: border),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(AppSpacing.radiusInput)),
      ),
    ),
    dividerTheme: DividerThemeData(color: border, space: 1, thickness: 1),
  );
}
