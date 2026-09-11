# Financial System — Desktop App

Desktop application (POS / financial management) for the retail system.

Built with **Flutter Desktop** (Windows first; macOS/Linux possible). Connects to the backend API. The codebase is intended to be reused later for the mobile app.

## Planned features

- Login (same credentials on all machines)
- Product management + barcode label printing
- Barcode scanning (USB/Bluetooth scanner = keyboard input → API lookup)
- Point of Sale (scan → cart → checkout → receipt)
- Customer profiles
- Stock levels & low-stock alerts
- Sales reports

## Structure

```
lib/
  main.dart
  screens/     # login, pos, products, customers, stock, reports
  services/    # API client
  models/      # data models
```

## Related repo

Backend API: `financial-system-api`

## Status

Planning phase — see project roadmap.
