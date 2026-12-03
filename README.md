# Soundcheck

System rezerwacji płatnych konsultacji dotyczących sprzętu muzycznego. Projekt zaliczeniowy z przedmiotu *Bazy danych w aplikacjach internetowych* (ASP.NET Core MVC, Entity Framework Core, SQL Server).

## Opis systemu

**Cel.** Osoba, która chce kupić sprzęt muzyczny (gitarę, syntezator, wyposażenie studia), umawia godzinną konsultację z ekspertem, który zna się na danej kategorii sprzętu.

**Użytkownicy**

| Rola | Kto to jest |
| --- | --- |
| Client | Każdy zarejestrowany użytkownik. Przegląda konsultantów, rezerwuje terminy i wystawia opinie. |
| Consultant | Ekspert wskazany przez administratora. Prowadzi własny profil i terminy, potwierdza i kończy konsultacje. |
| Admin | Zarządza kategoriami sprzętu, nadaje użytkownikom rolę konsultanta i ogląda raport przychodów. |

Role są addytywne: każdy nowy użytkownik dostaje rolę Client, a Consultant i Admin są nadawane dodatkowo.

**Główne funkcjonalności**

- Rejestracja i logowanie (ASP.NET Core Identity), role z różnymi uprawnieniami.
- Lista konsultantów z filtrowaniem po kategorii sprzętu, wyszukiwaniem po nazwisku i średnią oceną.
- Rezerwacja wolnego terminu, lista własnych rezerwacji i anulowanie.
- Panel konsultanta: potwierdzanie rezerwacji i oznaczanie konsultacji jako odbytych.
- Opinie (ocena 1-5 i komentarz) wystawiane po odbytej konsultacji.
- Konsultant sam uzupełnia profil (opis, stawka, specjalizacje z latami doświadczenia) i zarządza terminami.
- Admin: pełny CRUD kategorii sprzętu, nadawanie roli konsultanta, raport przychodów.
- Historia statusów rezerwacji widoczna dla klienta, konsultanta i admina.
- Rekomendacje konsultantów: ranking według oceny, doświadczenia w wybranej kategorii i bliskości wolnego terminu, z opcjonalnym limitem stawki.
- Strona główna z opisem systemu.

**Proces biznesowy**

1. Klient wybiera konsultanta i wolny termin, podaje kategorię sprzętu i temat. Rezerwacja dostaje status `Pending`.
2. Konsultant potwierdza rezerwację (`Confirmed`), a po rozmowie oznacza ją jako odbytą (`Completed`).
3. Klient wystawia opinię, która wchodzi do średniej oceny konsultanta.
4. Klient może anulować rezerwację w statusie `Pending` lub `Confirmed`, a termin wraca do puli wolnych.

## Technologie

- .NET 10, ASP.NET Core MVC (Razor), Entity Framework Core, ASP.NET Core Identity
- SQL Server 2022 uruchamiany w Dockerze
- xUnit i EF Core InMemory do testów jednostkowych

## Model danych

```mermaid
erDiagram
    AspNetUsers ||--o| ConsultantProfiles : "ma profil"
    AspNetUsers ||--o{ Bookings : "rezerwuje"
    ConsultantProfiles ||--o{ AvailabilitySlots : "wystawia"
    ConsultantProfiles ||--o{ ConsultantCategories : "specjalizuje się"
    EquipmentCategories ||--o{ ConsultantCategories : "jest obsługiwana"
    EquipmentCategories ||--o{ Bookings : "dotyczy"
    AvailabilitySlots ||--o{ Bookings : "jest rezerwowany"
    Bookings ||--o| ConsultationReviews : "jest oceniana"
    Bookings ||--o{ BookingStatusHistory : "ma historię"

    AspNetUsers {
        string Id PK
        string Email
        string FullName
    }
    ConsultantProfiles {
        int Id PK
        string UserId FK
        string Bio
        decimal HourlyRate
        bool IsActive
    }
    EquipmentCategories {
        int Id PK
        string Name
        string Description
    }
    ConsultantCategories {
        int ConsultantProfileId PK
        int EquipmentCategoryId PK
        int YearsOfExperience
    }
    AvailabilitySlots {
        int Id PK
        int ConsultantProfileId FK
        datetime StartTime
        datetime EndTime
        bool IsBooked
    }
    Bookings {
        int Id PK
        string ClientId FK
        int AvailabilitySlotId FK
        int EquipmentCategoryId FK
        string Topic
        string Status
        decimal Price
        datetime CreatedAt
    }
    ConsultationReviews {
        int Id PK
        int BookingId FK
        int Rating
        string Comment
    }
    BookingStatusHistory {
        int Id PK
        int BookingId FK
        string OldStatus
        string NewStatus
        datetime ChangedAt
    }
```

Poza tabelami z diagramu Identity tworzy standardowe tabele `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins` i `AspNetUserTokens`.

**Relacje**

- Użytkownik – profil konsultanta: 1:0..1.
- Konsultant – kategorie sprzętu: N:M przez tabelę łączącą `ConsultantCategories` (z dodatkowym polem `YearsOfExperience`).
- Konsultant – terminy: 1:N. Termin – rezerwacje: 1:N, ale co najwyżej jedna aktywna (patrz indeks filtrowany niżej).
- Rezerwacja – opinia: 1:0..1. Rezerwacja – historia statusów: 1:N.

## Obiekty SQL

Wszystkie są tworzone przez migrację `AddSqlObjects` i faktycznie używane w aplikacji.

| Typ | Nazwa | Przeznaczenie | Gdzie używane |
| --- | --- | --- | --- |
| Procedura | `sp_BookConsultation` | W jednej transakcji z blokadą sprawdza slot (istnieje, wolny, przyszły) i kategorię konsultanta, liczy cenę ze stawki i długości slotu, tworzy rezerwację `Pending` i zajmuje slot. Błędy zgłasza przez `THROW` (kody 50001-50003). | `BookingService.BookConsultationAsync` (formularz rezerwacji) |
| Procedura | `sp_CancelBooking` | Anuluje rezerwację w statusie `Pending` lub `Confirmed` i zwalnia slot (kody 50010 i 50011). | `BookingService.CancelBookingAsync` (lista „My bookings") |
| Funkcja | `fn_ConsultantAverageRating` | Zwraca średnią ocenę konsultanta z opinii lub `NULL`, gdy nie ma opinii. | `ConsultantRatingService` przez `DbFunction`, lista konsultantów i rekomendacje |
| Trigger | `trg_Bookings_StatusHistory` | `AFTER UPDATE` na `Bookings`: każdą zmianę statusu zapisuje w `BookingStatusHistory` (stary status, nowy status, czas). | Każda zmiana statusu (potwierdzenie, zakończenie, anulowanie); historia widoczna na stronie „History” rezerwacji |
| Widok | `vw_ConsultantRevenueReport` | Odbyte konsultacje zgrupowane po konsultancie i kategorii: liczba konsultacji i suma przychodu. | `ReportsController.Revenue` (raport admina) |

## Indeksy i ograniczenia

| Obiekt | Uzasadnienie |
| --- | --- |
| Indeks `Bookings (ClientId, Status)` | Lista rezerwacji klienta filtruje po klientcie, a statusy służą do pokazywania akcji. |
| Indeks `AvailabilitySlots (ConsultantProfileId, StartTime)` | Wyszukiwanie przyszłych slotów konsultanta, sprawdzanie nakładania się terminów. |
| Unikalny indeks filtrowany `Bookings.AvailabilitySlotId` (`WHERE Status <> 'Cancelled'`) | Slot może mieć tylko jedną aktywną rezerwację, a po anulowaniu można go zarezerwować ponownie. |
| Unikalne: `EquipmentCategories.Name`, `ConsultantProfiles.UserId`, `ConsultationReviews.BookingId` | Brak duplikatów kategorii, jeden profil na użytkownika, jedna opinia na rezerwację. |
| `CK_AvailabilitySlots_EndAfterStart` | Koniec terminu musi być po jego początku. |
| `CK_ConsultationReviews_Rating` | Ocena w zakresie 1-5. |
| Klucze obce z `Restrict` w `Bookings` | Zapobiegają wielokrotnym ścieżkom kaskadowym w SQL Server i zachowują historię rezerwacji. |

## Uruchomienie

**Wymagania:** .NET 10 SDK, Docker Desktop, opcjonalnie narzędzie `dotnet-ef`.

1. Sklonuj repozytorium.
2. W głównym folderze (obok pliku `.sln` i `docker-compose.yml`) utwórz plik `.env` z hasłem do bazy. Hasło musi mieć min. 8 znaków oraz wielkie i małe litery, cyfry i znak specjalny (bez `$ ; = " '`):
   ```
   MSSQL_SA_PASSWORD=YourStrongPassword1!
   ```
3. Uruchom bazę: `docker compose up -d`.
4. W folderze projektu `Soundcheck.Web` ustaw connection string w User Secrets (hasło jak w `.env`):
   ```
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=Soundcheck;User Id=sa;Password=YourStrongPassword1!;TrustServerCertificate=True"
   ```
   Jeśli komenda zgłosi brak `UserSecretsId`, najpierw wykonaj `dotnet user-secrets init`.
5. Uruchom aplikację: `dotnet run --project Soundcheck.Web` albo z Ridera.

**Przygotowanie bazy.** W środowisku Development aplikacja przy starcie sama stosuje migracje (`MigrateAsync`), co tworzy tabele oraz procedury, funkcję, trigger i widok, a następnie wypełnia bazę danymi demonstracyjnymi (role, konta, kategorie, konsultanci z terminami). Migracje można też zastosować ręcznie: `dotnet ef database update`. Pełny reset bazy: `docker compose down -v`, potem `docker compose up -d`.

**Konta demonstracyjne** (hasło każdego: `Soundcheck123!`)

| Konto | Role |
| --- | --- |
| `admin@soundcheck.local` | Admin |
| `anna.nowak@soundcheck.local` | Consultant |
| `tomasz.wrobel@soundcheck.local` | Consultant |
| `client.one@soundcheck.local` | Client |
| `client.two@soundcheck.local` | Client |

Dane demonstracyjne tworzone są tylko w środowisku Development.

## Testy

```
dotnet test
```

Projekt `Soundcheck.Tests` zawiera 42 testy jednostkowe na bazie InMemory: lista i szczegóły konsultantów (filtry, wyszukiwanie, oceny, sloty), tworzenie kategorii (poprawne i duplikat), serwis rezerwacji (potwierdzanie, kończenie, opinie, zły konsultant, zły status, podwójna opinia), zarządzanie slotami (walidacja czasu, nakładanie, usuwanie), edycja profilu konsultanta (walidacja aktywacji, specjalizacje), historia rezerwacji (dostęp uczestników, brak dostępu dla obcych) oraz serwis rekomendacji (punktacja, filtrowanie, ranking, limity).

Testy nie obejmują procedur, funkcji, triggera i widoku, bo InMemory nie wykonuje SQL, ani atrybutów `[Authorize]`. Te elementy sprawdza się ręcznie w działającej aplikacji.

## Struktura repozytorium

```
Soundcheck.sln
docker-compose.yml
Soundcheck.Web/
    Controllers/      kontrolery MVC
    Data/             ApplicationDbContext, DatabaseSeeder
    Migrations/       migracje EF Core, w tym AddSqlObjects
    Models/           encje
    Services/         BookingService, ConsultantRatingService, ApplicationUserManager
    ViewModels/       modele formularzy i widoków
    Views/            widoki Razor
Soundcheck.Tests/     testy jednostkowe
docs/screenshots/     zrzuty ekranu
```

## Zrzuty ekranu

**Baza danych i infrastruktura**

![Kontener SQL Server](docs/screenshots/01-docker-container.png)
![Tabele w bazie](docs/screenshots/02-database-tables.png)
![Struktura tabeli Bookings](docs/screenshots/03-bookings-table-structure.png)
![Historia migracji](docs/screenshots/04-migrations-history.png)
![Historia statusów zapisana przez trigger](docs/screenshots/05-status-history-table.png)

**Aplikacja**

![Lista kategorii](docs/screenshots/06-categories-list.png)
![Walidacja formularza kategorii](docs/screenshots/07-category-validation.png)
![Lista konsultantów z filtrem i ocenami](docs/screenshots/08-consultants-list.png)
![Profil konsultanta ze slotami](docs/screenshots/09-consultant-details.png)
![Formularz rezerwacji](docs/screenshots/10-booking-form.png)
![Moje rezerwacje](docs/screenshots/11-my-bookings.png)
![Panel konsultanta](docs/screenshots/12-consultant-panel.png)
![Formularz opinii](docs/screenshots/13-review-form.png)
![Raport przychodów](docs/screenshots/14-revenue-report.png)
![Moje sloty](docs/screenshots/15-consultant-slots.png)
![Profil konsultanta](docs/screenshots/16-consultant-profile.png)
![Zarządzanie konsultantami](docs/screenshots/17-admin-consultants.png)
![Odmowa dostępu](docs/screenshots/18-access-denied.png)
![Strona 404](docs/screenshots/19-not-found.png)
![Historia statusów rezerwacji](docs/screenshots/21-booking-history.png)
![Rekomendacje konsultantów](docs/screenshots/22-recommendations.png)
![Strona główna](docs/screenshots/23-home-page.png)

**Testy**

![Wyniki testów jednostkowych](docs/screenshots/20-unit-tests.png)

## Decyzje projektowe

- **Rezerwacja i anulowanie jako procedury składowane.** Obie operacje zmieniają kilka tabel i muszą być atomowe. Blokada `UPDLOCK, HOLDLOCK` na slocie chroni przed podwójną rezerwacją przy równoległych żądaniach.
- **Pozostałe operacje przez EF Core.** Potwierdzanie, kończenie, opinie, CRUD kategorii i zarządzanie profilem to proste zmiany jednej encji, więc nie wymagają procedur.
- **Slot–rezerwacja jako 1:N z filtrowanym indeksem unikalnym.** Pierwotna relacja 1:1 blokowała slot na zawsze po anulowaniu rezerwacji.
- **Statusy zapisane jako tekst.** Trigger, widok i procedury są czytelne, a w bazie widać `Completed` zamiast liczby.
- **Trigger zadeklarowany w modelu (`HasTrigger`).** Bez tego EF Core nie zapisuje poprawnie do tabel z triggerami.
- **Funkcja SQL za interfejsem `IConsultantRatingService`.** InMemory nie przetłumaczy funkcji SQL, a interfejs pozwala podstawić atrapę w testach.
- **Role addytywne.** Konsultant i admin mogą też rezerwować konsultacje, więc rola Client jest nadawana każdemu przy rejestracji.
- **Klasyczna klasa `Program` z metodą `Main`,** bez instrukcji najwyższego poziomu.
- **Zasady w jednym miejscu.** Walidacja formularzy w atrybutach modeli, reguły biznesowe rezerwacji w bazie i serwisach, a ochrona dostępu atrybutami `[Authorize]`, uzupełniona ukrywaniem przycisków w widokach.
- **Rekomendacje jako punktacja w kodzie.** Wynik to `10 × średnia ocena (3,0, gdy brak opinii) + lata doświadczenia w kategorii (maks. 20) + 5 punktów, gdy najbliższy wolny termin jest w ciągu 3 dni`. Remis rozstrzyga niższa stawka, potem nazwisko. Wzór jest statyczną metodą, więc testuje się go bez bazy, a średnia ocena pochodzi z funkcji SQL.
