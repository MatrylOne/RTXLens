# RTX Lens na Linuxie

Port [RTX Lens](https://github.com/Codeh4ck/RTXLens) na Linuxa (gałąź `linux-port`). Ten sam serwis, aplikacja
desktopowa i powiadamiacz co w wersji Windows. Aplikacja mobilna działa bez zmian.

## Instalacja

Wymagania: sterownik NVIDIA (z `libnvidia-api.so.1` i `libnvidia-ml.so.1`), .NET 10, systemd, PipeWire lub PulseAudio.

```bash
sudo apt install dotnet-sdk-10.0
```

```bash
bash linux/install.sh
```

Skrypt uruchamiasz jako zwykły użytkownik (poprosi o sudo). Instaluje:

| Co | Gdzie |
| --- | --- |
| Program | `/opt/rtxlens` |
| Serwis (działa jako root) | `rtxlens.service` |
| Ustawienia i historia (odczyt dla grupy instalującego użytkownika) | `/var/lib/rtxlens` |
| Reguła udev (ModemManager nie rusza WireView) | `/etc/udev/rules.d/70-rtxlens.rules` |
| Autostart powiadamiacza | `~/.config/autostart/rtxlens-notifier.desktop` |

Potem otwórz **RTX Lens** z menu aplikacji. Logi: `journalctl -u rtxlens -f`.

Instalator najpierw buduje program w `~/.cache`, a potem podmienia `/opt/rtxlens` na nową wersję. Jeśli usługa
nie wystartuje, przywraca poprzednią wersję i jej plik jednostki, a skrypt kończy się błędem.

Instalator odmówi działania, jeśli `dotnet` (po rozwiązaniu dowiązań symbolicznych) albo któryś z jego katalogów
nadrzędnych nie należy do roota lub jest zapisywalny przez grupę albo innych. Serwis działa jako root, więc nie może
uruchamiać pliku, który zwykły użytkownik może podmienić. `/usr/lib/dotnet/dotnet` z pakietu APT przechodzi
tę kontrolę.

Aktualizacja: ponownie `bash linux/install.sh` (ustawienia zostają).
Usunięcie: `bash linux/uninstall.sh` (z `--purge` kasuje też ustawienia).

## Praca w zasobniku

Aby zamknięcie okna nie kończyło programu, włącz w **Settings** opcję **Close to system tray**. Okno przywrócisz
z ikony na górnym pasku, a program zamkniesz przez **Exit** w jej menu. Start razem z sesją: **Start at sign-in**,
opcjonalnie ze startem zminimalizowanym.

## Co działa

| Funkcja | Stan na Linuxie | Sprawdzone na sprzęcie |
| --- | --- | --- |
| Thermal Grizzly WireView Pro II: piny, moc, temperatury, usterki | działa | tak (firmware 5, RTX 5090) |
| WireView: odczyt ustawień urządzenia | działa | tak |
| WireView: zapis ustawień, kasowanie usterek | ten sam kod co w Windows | **nie** |
| NVIDIA: zegary, napięcie, temperatura rdzenia i VRAM, wentylatory, PCIe, limity | działa | tak (RTX 5090) |
| Zmiana limitu mocy GPU przez ostrzeżenia (NVML) | zaimplementowane | **nie** |
| Wyłączenie komputera po ostrzeżeniu (`systemctl poweroff`) | zaimplementowane | **nie** |
| ASUS Astral: prądy na pinach (przez `/dev/i2c-*`) | zaimplementowane | **nie**, brak karty |
| Zasilacze MSI Ai1300TS / Ai1600TS (hidraw) | zaimplementowane | **nie**, brak zasilacza |
| Aplikacja mobilna: parowanie i dostęp w sieci lokalnej | działa | tak (telefon) |
| Ikona w zasobniku, zamykanie do zasobnika | działa | tak (GNOME) |
| Popupy i dźwięki ostrzeżeń | zaimplementowane | **nie** |

## Różnice względem Windows

- Okna mają systemowy pasek tytułu zamiast własnego, w stylu Windows.
- **Brak** MSI Afterburner Safeguard+ (Afterburner nie istnieje na Linuxie).
- **Brak** widgetu Corsair Xeneon Edge (wymaga iCUE).
- **Brak** hotspotu i temperatur poszczególnych kości VRAM na RTX 50. W Windows robi to sterownik PawnIO;
  temperatura junction VRAM jest dostępna.
- **Brak** automatycznego przekierowania portów UPnP. Router konfigurujesz ręcznie.
- Zapora: opcja w aplikacji dodaje regułę `ufw` ograniczoną do sieci prywatnych: `10.0.0.0/8`, `172.16.0.0/12`
  i `192.168.0.0/16`. Dostęp z zewnątrz dodajesz ręcznie osobną regułą `ufw`.
- Aplikacja nie sprawdza sama aktualizacji, bo wydania upstream to instalatory Windows.
- Parowaniem telefonu może zarządzać root i użytkownik, który uruchomił instalator.
- Dane parowania leżą w pliku dostępnym tylko dla roota (w Windows są szyfrowane DPAPI).
- Lokalne API odrzuca żądania ze stron w przeglądarce (z nagłówkiem `Origin` lub `Sec-Fetch-Site`).

## Rozwiązywanie problemów

- **Przycisk kodu QR jest wyszarzony:** w **Configuration → Mobile Access** włącz dostęp, wybierz lokalny adres IPv4
  i wpisz publiczny adres IPv4, potem **Apply**. Publiczny adres jest wymagany także w sieci lokalnej, ale port na routerze
  nie musi być otwarty.
- **Brak WireView:** sprawdź `ls /dev/serial/by-id/` i `journalctl -u rtxlens`. Nie uruchamiaj jednocześnie
  innego programu korzystającego z tego portu. Jeśli wtyczka została wyłączona automatycznie, włącz ją w
  **Configuration**.
- **Brak ikony w zasobniku (GNOME):** potrzebne jest rozszerzenie AppIndicator. Bez niego okno nie chowa się do zasobnika.

## Aktualizacja z oryginału

```bash
git fetch upstream
git rebase upstream/main
```

Zdalne repozytorium `upstream` wskazuje na oryginał, a wysyłanie na nie jest wyłączone. Jeśli go jeszcze nie ma:

```bash
git remote add upstream https://github.com/Codeh4ck/RTXLens.git
git remote set-url --push upstream DISABLED
```

Włącz `git rerere` (`git config rerere.enabled true`), żeby powtarzające się konflikty rozwiązywały się same.
Po rebase uruchom oba zestawy testów (polecenia poniżej).

## Praca nad kodem

```bash
dotnet run --project tests/Backend -c Release
```

```bash
dotnet run --project tests/Desktop -c Release
```

Skrypty powłoki uruchamiaj przez `bash`, jeśli repozytorium leży na NTFS (brak bitu wykonywalności).
