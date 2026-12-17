# Sprzątacz poczty – uruchomienie

## 1. Komputer
- Visual Studio 2026 (Community jest darmowe).
- W Visual Studio Installer zaznacz obciążenie ".NET Multi-platform App UI development".

## 2. Gmail (dla każdego adresu)
1. Włącz weryfikację dwuetapową.
2. Wejdź na https://myaccount.google.com/apppasswords i utwórz hasło do aplikacji.

## 3. Telefon
1. Ustawienia > Informacje o telefonie > stuknij 7 razy w "Numer kompilacji".
2. W opcjach programisty włącz "Debugowanie USB".
3. Podłącz telefon kablem i zaakceptuj pytanie na ekranie.

## 4. Uruchomienie
1. Rozpakuj ZIP i otwórz MailCleaner.csproj w Visual Studio.
2. Poczekaj na pobranie pakietów, wybierz swój telefon z listy obok przycisku Start.
3. Naciśnij Start (F5). Aplikacja zostanie na telefonie po odłączeniu kabla.

## 5. Użycie
Ustawienia > dodaj konto > Skanuj > stuknij nadawcę i wybierz, co zrobić.

- Skanowane jest do 2000 najnowszych maili z Odebranych na każdym koncie.
- Maile z gwiazdką są pomijane.
- "Usuwaj zawsze" działa przy każdym kolejnym skanowaniu (nie w tle).
- Usunięte maile są w koszu Gmaila przez 30 dni.

## 6. AI (opcjonalnie)
Klucz API utworzysz w https://console.anthropic.com (płatne za użycie).
Przycisk "Podpowiedz AI" wysyła dla 40 nadawców: adres, nazwę, liczbę maili i do 3 tematów.
