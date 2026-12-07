# MSI MAG Control — Izvršene promjene

## Lokalizacija (jezik)
- **Popravljen bug:** jezik se nije refreshao nakon promjene (npr. "Language" je ostao na engleskom).
  - `RefreshCurrentPage()` sada ažurira `NameLabel` za svaki red (`LocalizationService.T("Osd." + item.Name)`).
  - `BuildDetail()` koristi lokalizovani naslov: `LocalizationService.T("Osd." + item.Name)`.
  - `AddSliderBlock()` koristi lokalizovan naziv stavke.
- Dodan ključ `"Header.GameMode"` u sve jezike (en, zh, fr, de, it, es, ru, pt).
- Dodani fehlujući `"Page."` ključevi za kineski (`zh`) jezik, tako da glavni meni (Gaming / Professional / Image / Settings / Profiles) sada prikazuje kineski prevod.

## Zaglavlje (header)
- `UpdateHeaderValues()` sada prikazuje aktivan preset (Game Mode / Pro Mode) uz ime preseta (npr. `Gaming • FPS`, `Professional • Office`).
- Pri startu aplikacija detekuje aktivan preset sa monitora po Brightness (0x10) i Contrast (0x12) vrednostima (`DetectActivePreset()`), tako da zaglavlje pri pokretanju pokazuje stvarno stanje, a ne stalno "Office".
- Kada se pređe između Gaming i Professional stranice, zaglavlje se automatski osvježava (`ShowPage` poziva `UpdateHeaderValues()`).
- Preseti su exkluzivni: ako je odabran Gaming, briše se Pro Mode i obrnuto (`ApplyPresetAsync`).

## Footer
- Dodat desni deo footera sa live vrednostima:
  - `Brightness: XX`
  - `Contrast: XX`
  - `Color Temp: Normal / Warm / Cool / Custom RGB`
  - `FW.013` (desno)
- Vrednosti se ažuriraju live kada se menjaju u appi (`WriteAsync` poziva `UpdateHeaderValues()` nakon uspešnog upisa).
- StatusText ("Ready") ostaje sa leve strane footera.

## Single instance
- Aplikacija dozvoljava samo jednu aktivnu instancu (`App.xaml.cs` koristi `Mutex`).
- Ako pokreneš drugi put app, fokusira se već pokrenuti prozor (ako je minimizovan, vraća se na ekran) i druga instanca se gasi.

## Build / Publish
- `publish\win-x64\` je **self-contained** build (`.NET` runtime je ugrađen u folder).
- Aplikacija ne zavisi od instaliranog .NET runtimea na računaru.
- Pokreće se putem `publish\win-x64\MSI MAG Control.exe`.

## Datoteke koje su menjane
- `MainWindow.xaml` — footer sa Brightness / Contrast / Color Temp
- `MainWindow.xaml.cs` — lokalizacija redova, detekcija preseta pri startu, footer logika, exkluzivni preseti, single instance fokus (u App.xaml.cs)
- `App.xaml.cs` — single instance Mutex + fokus postojećeg prozora
- `Services/LocalizationService.cs` — `"Header.GameMode"` ključ u svih 8 jezika, fehlujući `"Page."` ključevi za kineski