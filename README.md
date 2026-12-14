# CS Manager (arbetsnamn)

Ett eget managerspel i esportsvärlden, inspirerat av taktiska 5v5-skjutspel. Du tar över ett lag, bygger truppen på transfermarknaden och ser matcherna spelas runda för runda. Alla lag, spelare och kartor är påhittade.

## Kom igång

1. Installera **Unity 6** (6000.0 LTS, en annan 6000.x fungerar också) via Unity Hub.
2. Öppna mappen som projekt i Unity Hub (*Add project from disk*).
3. Öppna valfri scen (eller den tomma standardscenen) och tryck **Play**. Spelet startar av sig självt via `GameBootstrap`, ingen scen behöver byggas för hand.

## Vad som finns i första versionen

- **Liga:** 8 lag, dubbelserie (14 omgångar), tabell med poäng och rundskillnad, prispengar och nya säsonger.
- **Spelare:** roller (Entry, AWP, Support, Lurker, IGL), sex attribut, potential, form, moral, lön och kontrakt. Unga spelare utvecklas, äldre tappar.
- **Trupp:** välj startfemma, förläng kontrakt, sälj eller släpp spelare.
- **Transfermarknad:** köp från andra lag eller värva free agents. Bra spelare kan tacka nej till lag med lågt rykte. AI-lag värvar också.
- **Träning:** veckofokus på aim, taktik, utility eller vila.
- **Matchmotor:** mapveto, MR12 med övertid, ekonomi (pistol/eco/force/fullköp, förlustbonus, sparade vapen), dueller per spelare, bombplant/desarmering, clutchar, killfeed och en egen rating.
- **Matchvy:** rundorna spelas upp en i taget med live-poäng (1x, 4x eller hoppa till slut), och du kan se repriser i schemat.
- **3D:** en Blender-genererad spelarfigur står i lagfärg bakom menyerna.

## Struktur

| Mapp | Innehåll |
| --- | --- |
| `Assets/Scripts/Core` | All spellogik i ren C# utan Unity-beroenden (`noEngineReferences`). |
| `Assets/Scripts/Game` | Unity-delen: bootstrap, IMGUI-gränssnitt och 3D-bakgrund. |
| `Assets/Resources/Models` | Modeller som genereras av Blender-skripten. |
| `Blender/` | Python-skript som bygger modellerna. |
| `Tools/CoreTests` | Testkörning av spellogiken utanför Unity. |

## Testa logiken utan Unity

```
dotnet run --project Tools/CoreTests            # tester och balansstatistik
dotnet run --project Tools/CoreTests -- --demo  # skriver ut en hel match runda för runda
```

Testerna körs även i GitHub Actions på varje pull request.

## Bygga om spelarmodellen

```
blender --background --python Blender/generate_player_figure.py
```

## Antaganden i första versionen (lätta att ändra)

- Gränssnittet är på svenska och ritas med IMGUI för att slippa scen- och prefab-arbete. Nästa steg är UI Toolkit med riktig layout.
- Matcher är bäst av en karta. Balanskonstanterna ligger överst i `MatchSimulator` (t.ex. `DuelSpread`).
- Ingen sparfunktion än.
