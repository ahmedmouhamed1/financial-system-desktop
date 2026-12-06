# Cashier, barcodes and printing (version 1.5)

Everything below works offline. The app talks only to its own local service on this PC (127.0.0.1),
prints through the Windows printer driver and never contacts the internet.

## First-time setup (once per PC)

1. Run `FinancialWorkspace-1.5.0-setup.exe`. If it stops with "Setup was unable to create the directory ...Tempis-....tmp. Error 5: Access is denied", double-click **Install-FinancialWorkspace.cmd** in the same folder instead: it runs the same setup with its temporary files in an `installer-temp` folder next to it. Keep **Start Financial Workspace automatically when Windows
   starts** ticked (it is on by default) so the app opens by itself every time the PC is turned on and
   the user signs in. It can be switched off or on later in the app: **Printing** page, first switch.
1. Install the printer driver for the Xprinter XP-233B and print a Windows test page.
2. In the app open **Printing** (sidebar):
   - **Label printer** and **Receipt printer**: pick the XP-233B (or leave "Windows default printer").
   - **Label size**: the size of your label roll in millimetres (default 40 x 30).
   - **Receipt paper width**: 58 mm for the XP-233B (it takes 20–60 mm paper); 80 mm for an 80 mm printer.
   - Shop name, phone and receipt footer are printed on every receipt.
   - Turn on **Open the cash drawer after cash sales** if a drawer is plugged into the printer.
   - Use **Test print** for a label, a receipt and the drawer.
3. Plug in the USB barcode scanner. No driver or setting is needed: it types like a keyboard.

> If labels come out on the wrong size, set the same paper size in the printer's own Windows
> "Printing preferences" (Stock / Paper size). The app asks the driver for the configured size, but some
> drivers only use their own setting.

## Barcodes on items

- Every item can have a **barcode**. Scan a product's manufacturer barcode into the Barcode field of the
  item form, or press **Generate barcode** to get a store barcode (EAN-13 starting with 20, which never
  clashes with manufacturer codes).
- Items without a barcode still get labels: the label encodes the item code (Code 128), and the cashier
  screen finds items by code too.
- The item detail page shows the barcode and **Print labels** (asks how many; defaults to the quantity in
  stock).
- Typos are caught: a 13-digit code with a wrong check digit is refused, and a barcode can belong to only
  one item.

## Cashier screen

Open **Cashier** at the top of the sidebar. The scan box always has the focus.

| Action | How |
| --- | --- |
| Customer | F3, type the mobile number (11 digits starting with 01). A known customer is found at once; a new number offers "Add new customer" (type the name, Enter). Required before paying |
| Add an item | Scan it, or type its name / code and press Enter |
| Add several | Type `3*` before the code, e.g. `3*2000000000015` |
| Item without a barcode | F6 (or "Find item"): type part of the name, Up/Down, Enter |
| Item sold by the meter | Scan or find it; the till asks for the length (e.g. 2.5). Or type `2.5*CODE` |
| Select a line | Up / Down arrows (or click) |
| Change quantity | F4, or + / - on the number pad, or the buttons on the line |
| Remove line | Del |
| Discount | F8 |
| Hold the sale / resume | F9, then "Resume" under Held sales |
| Pay | F12 moves to "Amount received"; type the cash and press Enter (or F12 again). Empty = exact amount |
| Clear the sale | Esc |

After paying, the change due is shown in large green numbers, the receipt prints (if enabled) and the
cash drawer opens (if enabled). "Reprint last receipt" and "Open cash drawer" are at the bottom right.

Every till sale is recorded on the customer entered with F3. Admins and staff can still sell on account or
in instalments with **Account / instalment sale** (the existing Sell screen).

## Items sold by the meter

Choose the unit **Meter (m)** in the item form and enter the **price per meter** as the sale price.
Stock-in quantities and sales accept decimal lengths (2.75 m); the line total is length x price per meter,
rounded to the piastre. Labels show the price as "/ m" and receipts show "2.5 m x price".

## Manual barcodes

For products that come without a barcode the manager can, in the item form, either press **Generate
barcode** (store EAN-13) or type their own short code (English letters, digits and - . /, e.g. `NAIL-05CM`).
Then print labels from the item page. Arabic text cannot be encoded in a barcode, so it is refused there.

## Invoices folder (PDF copies)

Every sale (till and account/instalment sales) and every customer payment is saved automatically as a PDF
named by its serial number: `SL-000123.pdf` for invoices, `PY-000045.pdf` for payments. Default folder:
`C:\ProgramData\FinancialWorkspace\Invoices` (next to the database). The folder can be changed, and opened,
on the **Printing** page under **Invoices (PDF)**. The PDF looks exactly like the printed receipt, Arabic
included, and needs no internet.

## Cashier log (managers)

**Cashier log** in the sidebar (owner/admin only) lists what each cashier did and when: sign-ins and wrong
passwords, new customers, every sale with its invoice number and total, held / resumed sales, sales cleared
without paying, cash drawer openings and receipt reprints. Filter by cashier, by day range and by action.

## Brand on receipts and invoices

Every printed receipt and every PDF invoice starts with **Top Electric** in large bold letters, centred at
the top. The name comes from **Shop name** on the Printing page (default "Top Electric").

## Who can do what

| | Owner / Admin (manager) | Staff | Cashier |
| --- | --- | --- | --- |
| Add or edit items, prices, barcodes | Yes | No | No |
| Receive stock (Stock In) | Yes | No | No |
| See purchase (cost) prices | Yes | Yes | No |
| Sell at the till, add customers | Yes | Yes | Yes |
| Account / instalment sales, payments | Yes | Yes | No |
| Print labels | Yes | Yes | No |
| Members, settings, audit log, void | Yes | No | No |

## Cashier accounts

In **Members** an admin presses **Add member** and chooses the role **Cashier (sell only)**, or changes an
existing member's role in the table. A cashier:

- sees only the Cashier screen and the Printing settings of their PC;
- sees selling prices only: purchase (cost) prices, price history and stock movements are never sent to a
  cashier, even by the API;
- cannot receive stock, edit items or prices, generate barcodes, record payments, void sales, or open the
  dashboard, reports, audit log or members;
- can look up customers by mobile number and add new customers.

Customer numbers everywhere in the app must be Egyptian mobile numbers: 11 digits starting with 01
(+20 and 0020 forms are converted automatically).

## What changed under the hood

- Stock items have a `Barcode` column; existing databases are upgraded automatically on first start
  (tested on a copy of the installed database). A SQL Server migration is included for LAN mode.
- The app starts its own local service on a free port and the service stops when the app closes
  (version 1.0 left it running). If it cannot start, the app shows a clear error screen.
- Each installation now has its own random sign-in key (stored next to the database) instead of the key
  that shipped in the configuration file.
- Logs are next to the database: `C:\ProgramData\FinancialWorkspace\logs`.
- Monthly instalments are counted from the first due date: Jan 31, Feb 28, Mar 31 (they used to drift to
  the 28th after February).
