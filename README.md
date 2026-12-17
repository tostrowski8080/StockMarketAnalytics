# StockAnalytics

Aplikacja webowa do monitorowania bieżących notowań, analizy fundamentalnej i porównywania spółek giełdowych z rynku amerykańskiego oraz polskiego.

## 1. Uruchomienie aplikacji

### Wymagania
- **Docker Desktop**

### Start
W głównym katalogu projektu uruchom:

```bash
docker compose up --build
```

Po uruchomieniu kontenerów aplikacja działa pod adresem: `http://localhost:3000`

## 2. Konfiguracja i setup po uruchomieniu

### Konta administratora i klucze API (`Backend/StockAnalytics.Api/appsettings.json`)

Wszystkie ustawienia startowe znajdują się w `appsettings.json` (można je też nadpisać zmiennymi środowiskowymi w `docker-compose.yml`):

* **`AdminAccounts`** – lista kont administratora zakładanych automatycznie przy starcie aplikacji (domyślnie jedno konto `admin`; można dopisać dowolną liczbę kolejnych).
* **`Jwt`** – klucz podpisujący i parametry tokenów uwierzytelniających.
* **`MarketData`** *(opcjonalne)* – klucze `AlpacaApiKey` / `AlpacaApiSecret`. Bez tych kluczy aplikacja w pełni działa na darmowych źródłach **Yahoo Finance** oraz **SEC EDGAR (XBRL)**.

### Pierwsze załadowanie danych

1. **Tryb automatyczny:** Jeśli w katalogu `Backend/StockAnalytics.Api/Data/` znajduje się plik `initial-historical-snapshot.json`, system wczyta go automatycznie przy pierwszym uruchomieniu .

2. **Odświeżenie danych z zewnętrznych API:**
* Zaloguj się na konto zdefiniowane w `AdminAccounts`.
* Przejdź do zakładki **Panel Admina** (`/admin`).
* Wybierz dostawców dla rynku USA i GPW, zaznacz pobieranie sprawozdań finansowych i uruchom synchronizację.

## 3. Funkcjonalności

* **Pulpit Rynku (`/`):** Przegląd 4 głównych indeksów z wykresami sesyjnymi, szerokości rynku, kondycji sektorów (przełącznik `USA` / `GPW`) oraz liderów obrotu. Kropka statusu w górnym pasku pokazuje stan połączenia na żywo (`LIVE` / `OFFLINE`).
* **Rankingi (`/rankings`):** Listy największych wzrostów, spadków i wolumenów. Użyj przycisków u góry, aby przełączyć horyzont (`1D` / `1W`) oraz rynek (`ALL` / `USA` / `GPW`).
* **Katalog i Karta Spółki (`/company`, `/company/:ticker`):** Wpisz ticker lub nazwę w górnej wyszukiwarce (lub wybierz spółkę z katalogu). Na karcie możesz zmieniać zakres wykresu (`1D`–`5Y`), typ wykresu (świecowy / obszarowy), sprawdzić wskaźniki wyceny na tle średniej branży, miary ryzyka ($\sigma$, $\beta$, MDD) oraz sprawozdania kwartalne (`Q`) i roczne (`FY`) z dynamiką `r/r`.
* **Skaner Spółek (`/screener`):** Ustaw własne przedziały wskaźników (np. `C/Z`, `D/E`, stopa dywidendy, `Beta`) lub kliknij gotowy preset. Przytrzymaj **`Shift` + klik na nagłówek kolumny**, aby sortować po wielu kolumnach naraz. Zaznacz 2–5 spółek i kliknij przycisk porównania, aby przenieść je bezpośrednio do Porównywarki.
* **Porównywarka (`/compare`):** Zestaw od 2 do 5 spółek na wspólnym wykresie. Przełączaj tryb skali między zmianą od **0%** a indeksem **100%** oraz porównuj wskaźniki i wyniki finansowe w tabelach poniżej.
* **Listy Obserwowanych (`/watchlists`):** Załóż konto (`/register`) i zaloguj się (`/login`), aby tworzyć własne listy spółek, dodawać walory bezpośrednio z Karty Spółki oraz śledzić średnią dzienną stopę zwrotu dla każdej listy.
* **Panel Administratora (`/admin`):** Widoczny po zalogowaniu na konto z rolą `Admin`. Służy do podglądu liczby rekordów w bazie, uruchamiania synchronizacji API, ustawiania api z których pobierane są dane w czasie rzecywistym, czyszczenia danych historycznych oraz eksportu/importu plików Snapshot.
