# Fee & Due Ledger: design handoff

This folder is the approved visual design for the Fee & Due Ledger frontend. It goes with
`UI_DESIGN_BRIEF.md` (parts A–D). Implement it as task **D9** of that brief.

Live canvas (for looking, not for copying): https://claude.ai/artifact/HiyziMNWVn32Yrqhu1GwYX

## What is in this folder

| File | What it is | How to use it |
| --- | --- | --- |
| `ledger.css` | **The design system.** Every token (light + dark), the app shell, sidebar, buttons, fields, tables, cards, badges, callouts, toasts, dialog, pagination, skeletons, breakpoints and print rules. Plain CSS with custom properties. | This becomes `frontend/src/index.css`, almost as is. |
| `artboards/*.dc.html` | One mock-up per screen and state. | Read them for **markup structure and class names**. They are design files, not React. |
| `canvas.json` | The canvas layout (which artboard is which). | Only for orientation. |

### About the `.dc.html` files

They use a small template format. When you read them:

- `{{name}}` is a template value, `<sc-if>` is a conditional, `<sc-for>` is a loop and
  `<dc-import name="Sidebar">` mounts another artboard file. Translate these into normal JSX.
- The `<script type="text/x-dc">` block at the bottom is mock-up logic only (fake data, demo
  validation). **Do not port it.** The app's real behaviour, API calls and validation stay as they
  are.
- `*Dark.dc.html` and `*Mobile.dc.html` only re-mount a screen with dark mode on, or at 375 px. There
  is no separate markup for them; dark mode and phone layouts come from `ledger.css`.
- Each artboard has a few "view" states (loading, empty, error, gate, success…). They show how
  each existing state should look.

## Screen → artboard map

| Route | Artboard | Notes |
| --- | --- | --- |
| shell (every page) | `Sidebar.dc.html` + `.app`, `.sb-slot` and `.main` in any screen | Left sidebar; becomes a top bar with scrollable tabs at ≤ 640 px |
| `/students` | `Students.dc.html` | Phone: table hidden, `.s-cards` list shown |
| `/students/:id` | `StudentDetail.dc.html` | টাকা নাও panel = `.panel-pay`; reverse dialog = `dialog.dlg` in `.backdrop` |
| `/admission` | `Admission.dc.html` | Two columns; sticky fee preview on the right |
| `/collections` | `Collections.dc.html` | Print layout: `CollectionsPrint.dc.html` (A4 landscape) |
| `/due-report` | `DueReport.dc.html` | As-of state: `.report-head.is-hist` + "Historical" badge |
| `/setup` | `Setup.dc.html` | Fee history timeline: `.history` + `.timeline` |
| `/receipts/:id` | `ReceiptScreen.dc.html` + `Receipt.dc.html` | A5 paper; reversed stamp: `ReceiptReversed.dc.html` |
| 404, error boundary | `Main.dc.html`, section 07 | |
| all components and states | `Main.dc.html` | Buttons × states, fields, badges, toasts… |

## Implementation rules (from the brief, part A4)

1. Use plain CSS in one file only. No UI library, Tailwind or CSS-in-JS.
2. Keep native `<select>`, `<input type="date">`, `<input type="datetime-local">` and `<dialog>`.
3. Keep tables as real `<table>`s with header cells.
4. **Don't change behaviour, API calls or validation.**
5. **Don't change any existing visible text.** New text is allowed only from the list below.
6. Keep `@media print` working: the receipt on A5 portrait, the collection report on A4 landscape.
   `ledger.css` already has `@page receipt` / `@page report`. Put class `print-receipt` on the
   receipt root and `print-report` on the collection report root.
7. Afterwards, run `npm run lint`, `npm run typecheck`, `npm test` and `npm run build` in `frontend/`,
   and fix anything that breaks.

## Things the CSS expects from the markup

- **Theme.** The root element gets `class="ledger theme-light"` or `class="ledger theme-dark"`.
  - Add the "Dark mode" toggle button (`.theme-toggle`, with `aria-pressed`) at the bottom of the
    sidebar.
  - Remember the choice in `localStorage`. If nothing is stored, default to
    `prefers-color-scheme`.
- **Fonts.** Add this to `index.html`:
  `<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Hind+Siliguri:wght@400;500;600;700&family=Inter:wght@400;500;600;700;800&family=JetBrains+Mono:wght@500;600&display=swap">`
- **Layout.** `.app` is a wrapping flex row: `.sb-slot` holds the sidebar `<aside>` and `<main
  class="main">` holds `.main-inner`.
- **Active nav link.** It uses `aria-current="page"`; React Router's `NavLink` sets this
  automatically.
- **Branch "not chosen" state.** Add `.is-none` to `.branch-box`.
- **Pending buttons.** Set `disabled`, set `aria-busy="true"`, put a `<span class="spinner">` first
  and show the pending label.
- **Field errors.** Add `aria-invalid="true"` on the control, plus `<p class="error" role="alert">`.
- **Money.** Use `.money` / `.num` (right-aligned, tabular figures), `.money-due`, `.money-paid` and
  `.money-neg`. Receipt, registration and mobile numbers use `.mono`.
- **Summary cards.** Use `<dl class="cards">` with `.card` children. Variants: `.card-due`,
  `.card-net`, `.card-net.is-neg` and `.card-zero`.
- **Refreshing tables.** Add `.busy-wrap.is-busy` plus `<span class="busy-bar">` on the panel.
- **Fee history.** The design shows it as a block below the program card's table. Keeping the
  current expandable detail row (with `colspan`) is fine too: put the `.timeline` inside that row.
- **Navigation order.** Nav items are grouped as Desk (Student তালিকা, ভর্তি), Reports (দৈনিক
  collection, Due report) and Admin (Setup). The five labels are unchanged.

## New visible text (update the tests for these, nothing else)

- **Sidebar:**
  - group headings `Desk`, `Reports`, `Admin`;
  - `Dark mode`, `All times in Dhaka (UTC+6)`;
  - `Receipts and reports use this branch.`, `Pick the branch this desk works at.`
- **Gate:** a helper line under `Select your branch first.`, e.g. `Use the Branch box at the top of
  the menu. …`
- **Page subtitles:** one muted line under each H1.
- **Card sub-labels:** `Fixed at admission · discount 10%`, `Still to collect`, `Nothing left to
  collect`, `N% of payable collected`, `receipts issued`, `before reversals`, `taken back out`,
  `should be in the drawer`, `admitted here`, `after discounts`, `at any branch`, `still to
  collect`.
- **Student list:**
  - a `ভর্তি` link button in the header;
  - a `Paid` badge when due is 0;
  - phone cards show `৳ X of ৳ Y`;
  - the no-match hint `Check the spelling, or try the mobile number.`
- **Student page:**
  - `Click a receipt number to print it again.`;
  - under `Fully paid. Nothing is due.` the line `Every taka of ৳ … is collected. Nice work.`
- **ভর্তি:**
  - `All are ticked. Untick what the student skips. N of M chosen.`;
  - preview heading `What they will pay`;
  - headline `Total payable` with the line `… fee − … discount (N%)`;
  - `Choose a program to see the fees.`;
  - discount chips `0%` `10%` `25%` `50%` `100%`;
  - `Copy` / `Copied`;
  - `Registration number. The student writes this down.`;
  - `Go to Setup →`;
  - `Admitting at … (…). Fees are frozen the moment you save.`
- **Collection report:**
  - eyebrow `Daily collection report`;
  - badge `Today · still open`;
  - `Previous day` / `Next day` buttons (aria-labels);
  - totals row `12 payments`;
  - `A quiet day: nothing to count.`
- **Due report:**
  - eyebrow `Branch due report`;
  - badges `Live` / `Historical`;
  - `N% collected` (overall and per program);
  - the per-row link `View students`;
  - a `Total` footer row;
  - in the empty state, a `ভর্তি →` link.
- **Setup:**
  - `Add a program`;
  - `Programs` heading with a count;
  - `N courses`;
  - `ICT · fee history` eyebrow;
  - `Created at ৳ …`;
  - column heads `Name` / `Fee (৳)`.
- **Receipt:**
  - amount in words, e.g. `Taka three thousand only`;
  - `Computer-generated receipt. Check the receipt number before you leave the desk.`;
  - on-screen hint `Prints on A5 portrait, black on white.`
- **A4 report print:**
  - `Printed … (Dhaka time)`, `Page 1 of 1`;
  - `Cash counted: ৳ ____`, `Cashier ____`, `Manager ____`.
- **404:** `This address isn’t in the ledger.`

If any addition is unwanted, drop it. None of them is needed for the layout to work.
