# ✦ FRAKTURA (v0.8.0) — Online taktická karetní aréna

![.NET](https://img.shields.io/badge/.NET-11.0-512BD4?logo=dotnet)
![Blazor](https://img.shields.io/badge/Blazor-Interactive_Server-512BD4?logo=blazor)
![Docker](https://img.shields.io/badge/Docker-Linux_Container-2496ED?logo=docker)
![Status](https://img.shields.io/badge/Verze-0.8.0_Prototype-7564a4)

**FRAKTURA** je online tahová strategická karetní hra pro dva hráče postavená na mechanice **časové kauzality a přepisování historie**[cite: 5]. Hráči nebojují na jedné statické ploše, ale vykládají své jednotky (časové projevy) a události do tří propojených časových období: **Minulosti**, **Přítomnosti** a **Budoucnosti**[cite: 4, 5].

Projekt je kompletně napsán v **C# (.NET 11.0)** na platformě **ASP.NET Core Blazor Interactive Server** s plně autoritativním serverovým enginem a okamžitou real-time synchronizací stavu mezi hráči.

---

## ⏳ Klíčové herní mechaniky

### 1. Tři časová období a šíření v čase (Evoluce)
Bojiště je rozděleno na 3 linie: **Minulost → Přítomnost → Budoucnost** (maximálně 3 projevy jednoho hráče v každém období)[cite: 4, 5].
* Na začátku každého společného kola se přeživší jednotky automaticky **šíří o jedno období kupředu** (*Minulost → Přítomnost → Budoucnost*)[cite: 4, 5].
* Při každém rozšíření vzniká v navazujícím období nový časový projev se samostatnými životy a jeho **síla roste $\times 1{,}5$ (zaokrouhleno nahoru)**[cite: 4, 5].
* Při příchodu do **Budoucnosti** se u řady karet aktivují silné speciální schopnosti (dobrání karty, bonusová energie, posílení útoku nebo štítu)[cite: 4, 5].

### 2. Časový kolaps a Časová kotva
Všechny mladší projevy jednotky si pamatují svého předka z dřívějšího období[cite: 4, 5]:
* **Kaskádové přepsání historie:** Pokud je zničen starší projev (např. v *Minulosti*), okamžitě zanikají i všechny jeho neukotvené mladší verze v *Přítomnosti* a *Budoucnosti*[cite: 4, 5].
* **⚓ Časová kotva (`anchor`):** Speciální událost, která vybraný projev ukotví v realitě – pokud jeho předek v minulosti padne, ukotvený projev kolaps přežije a může se dál šířit[cite: 4, 5].

### 3. Časové jizvy a Vrah paradoxu
* **🩸 Trhlina času (`scar`):** Vytvoří na soupeřově straně zvoleného období *časovou jizvu* do konce příštího společného kola[cite: 4]. Do období s aktivní jizvou nelze vykládat nové jednotky ani se do něj nemohou šířit starší projevy[cite: 4].
* **🌀 Vrah paradoxu (`paradox`):** Unikátní jednotka vykládaná do *Budoucnosti*, která obětuje vlastní neukotvený projev v *Minulosti*, okamžitě tam eliminuje nepřátelský neukotvený projev se silou $\le 4$ a zanechá jizvu v *Minulosti* na obou stranách bojiště[cite: 4, 5].

### 4. Manipulace s tahem (Vracení a přesouvání karet)
Během svého tahu má hráč plnou kontrolu nad svými akcemi předtím, než tah předá soupeři[cite: 4, 5]:
* **Vrácení karty do ruky:** Jakoukoliv kartu či událost zahranou v aktuálním tahu lze přetáhnout (nebo kliknutím vrátit) zpět do ruky[cite: 4, 5]. Engine přehraje stav od začátku tahu (`_turnStart`), vrátí energii a případně vrátí i karty, které na vrácené kartě kauzálně závisely[cite: 4, 5].
* **Přesun období a změna pořadí:** Jednotku vyloženou v aktuálním tahu lze přesunout do jiného povoleného období[cite: 4, 5]. Pořadí jednotek v rámci jednoho období lze libovolně měnit přetažením nebo šipkami `↑` / `↓`[cite: 4, 5].

### 5. Průběh zápasu a podmínky vítězství
* Každý hráč začíná s **20 body stability (❤️)**, balíčkem **32 karet** a počáteční rukou **4 karet**[cite: 4, 5].
* **⚡ Energie** začíná na hodnotě **3** a každé společné kolo stoupá o +1 až do maxima **7**[cite: 4, 5].
* **⚔️ Automatický střet:** Po odehrání tahů obou hráčů následuje automatický souboj[cite: 4, 5]. Jednotky vyložené v aktuálním kole ještě nebojují (*○ Nová*)[cite: 4, 5]. Bojující jednotky (*● Bojuje*) se v každém období spárují podle pořadí a současně si udělí poškození[cite: 4, 5]. Každá nespárovaná připravená jednotka způsobí **1 přímé poškození stability** soupeře[cite: 4, 5].
* Hra končí poklesem stability na $0$ nebo po **10 společných kolech** (při shodě stability rozhoduje součet síly živých projevů na bojišti)[cite: 4, 5].

---

## 🃏 Katalog karet (18 Archetypů)

Kompletní definice karet a složení startovního balíčku jsou uloženy v souboru `wwwroot/data/cards.json`[cite: 4]:

| ID | Název karty | Typ | ⚡ Cena | ⚔️ Síla | ❤️ Životy | Povolená období | Schopnost / Efekt | Počet v balíčku |
| :--- | :--- | :---: | :---: | :---: | :---: | :--- | :--- | :---: |
| `guardian` | **Prastarý strážce** | Jednotka | 2 | 2 | 4 | Minulost | Budoucnost: získá štít +2 životy. | 2× |
| `mage` | **Chronomág** | Jednotka | 3 | 2 | 3 | Minulost, Přítomnost | Při příchodu do Budoucnosti: +1 energie. | 2× |
| `scout` | **Časový průzkumník** | Jednotka | 1 | 1 | 2 | Minulost, Přítomnost | Budoucnost: +2 síla. | 2× |
| `hunter` | **Lovec okamžiků** | Jednotka | 3 | 3 | 3 | Přítomnost, Budoucnost | Budoucnost: +1 síla. | 2× |
| `titan` | **Budoucí titán** | Jednotka | 5 | 5 | 6 | Budoucnost | Silný okamžitý nástup. Nešíří se. | 2× |
| `archivist` | **Archivář ozvěn** | Jednotka | 2 | 2 | 3 | Minulost | Při příchodu do Budoucnosti: dober kartu. | 2× |
| `sentinel` | **Hlídač trhlin** | Jednotka | 3 | 3 | 4 | Přítomnost | Budoucnost: +1 život. | 2× |
| `phantom` | **Fantom času** | Jednotka | 2 | 3 | 2 | Všechna (náhodně) | Náhodné období; nešíří se; zaniká po 2 kolech. | 2× |
| `scar` | **Trhlina času** | Událost | 2 | — | — | Všechna | Vytvoří časovou jizvu na soupeřově straně zvoleného období do konce příštího kola. | 2× |
| `heal` | **Obnova kontinuity** | Událost | 2 | — | — | Všechna | Obnoví 3 stability hrdiny. | 2× |
| `warden` | **Strážce hranice** | Jednotka | 2 | 2 | 3 | Přítomnost, Budoucnost | Při příchodu do Budoucnosti: +1 síla. | 1× |
| `oracle` | **Věštkyně trhlin** | Jednotka | 3 | 2 | 4 | Minulost, Budoucnost | Při příchodu do Budoucnosti: dober kartu. | 1× |
| `anchor` | **Časová kotva** | Událost | 3 | — | — | Všechna | Ochrání vlastní neukotvený projev před přepsáním historie. | 1× |
| `epoch` | **Strážce epoch** | Jednotka | 3 | 2 | 5 | Minulost, Přítomnost | Při evoluci +1 život. V Budoucnosti získá další +1 život. | 2× |
| `assassin` | **Lovkyně paradoxů** | Jednotka | 3 | 3 | 3 | Přítomnost, Budoucnost | Při vyložení: udělí 1 poškození první nepřátelské jednotce ve stejné linii. | 2× |
| `root` | **Kořen času** | Jednotka | 2 | 1 | 4 | Minulost | Při každé evoluci obnoví 1 stabilitu. | 2× |
| `lasttitan` | **Titán poslední éry** | Jednotka | 6 | 6 | 6 | Budoucnost | Při vyložení: udělí 1 poškození všem nepřátelským projevům v Budoucnosti. | 2× |
| `paradox` | **Vrah paradoxu** | Jednotka | 5 | 4 | 3 | Budoucnost | Obětuje vlastní neukotvený projev v Minulosti a zničí tam nepřátelský se silou ≤ 4. | 1× |

---

## 🏗️ Architektura projektu (.NET 11.0)

Projekt dodržuje striktní oddělení zodpovědností (**1 třída/enum = 1 soubor**):

```text
Fraktura/
├── Configuration/          # Registrace DI kontejneru (ServiceConfiguration)
├── Enums/                  # Čisté výčtové typy (EraType, LobbyStatus, TurnActionType, AuthTab)
├── Extensions/             # Rozšiřující metody (EraTypeExtensions)
├── Models/                 # Doménové modely rozdělené podle kontextu:
│   ├── Cards/              # Card, CardInstance, CardCatalogData
│   ├── Board/              # UnitManifestation, TurnActionRecord
│   ├── Match/              # PlayerState, MatchState, BattleReport, CasualtyRecord
│   ├── Lobby/              # RoomPlayer, GameRoom, LobbySnapshot
│   └── Auth/               # UserAccount, AuthResult
├── Engine/                 # Herní jádro a správa dat:
│   ├── CatalogParser.cs    # JSON & REST API parser katalogu karet
│   ├── CatalogService.cs   # In-memory cache karet a generátor balíčků
│   └── GameEngine.cs       # Deterministický server-side herní engine
├── Services/               # Aplikační služby:
│   ├── AuthService.cs      # Registrace a přihlašování účtů (SHA-256)
│   ├── PlayerSession.cs    # Scoped relace hráče s obnovou přes sessionStorage
│   └── LobbyService.cs     # Matchmaking fronta, soukromé místnosti (?room=...) a notifikace
├── Components/             # Blazor Server UI:
│   ├── Game/               # CardView.razor, UnitView.razor, BattleModal.razor
│   ├── Layout/             # MainLayout.razor
│   └── Pages/              # Home.razor
└── wwwroot/
    ├── art/                # 18 ilustrací karet ve formátu WebP
    ├── data/cards.json     # Konfigurace karet a startovního balíčku
    └── app.css             # Kompletní stylování herní arény