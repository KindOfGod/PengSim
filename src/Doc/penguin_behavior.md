# Pinguinverhalten: Regelwerk

Stand: 2026-12-09. Umgesetzt als `PenguinKind.Huddling` in `Model/Penguins/HuddlingPenguin.cs`, mit den Startwerten aus Abschnitt 4 als Konstanten. Die Entscheidungen stehen in Abschnitt 6.

## 1. Zustand und Eingaben

| Größe | Bedeutung |
|---|---|
| T | Körpertemperatur des Pinguins. Einziger eigener Zustand. Startwert für alle: **T₀ = 36,9 °C** |
| Positionen | Positionen aller Pinguine zu Beginn des Schritts, also der `ISimulationStep start` von `GetDesiredMoves`. Temperaturen anderer Pinguine sind nicht sichtbar. |
| Belegung | Read-only-Sicht `IReadOnlySet<PenguinPosition>` auf `Simulation._occupiedCells`. Sie enthält während der Planung genau die belegten Felder zu Beginn des Schritts. `Contains` braucht im Mittel O(1). |
| φ | Windrichtung, aus der der Wind kommt, in Grad (`Weather.WindDirectionDegrees`) |
| v | Windgeschwindigkeit in m/s |
| T_air | Lufttemperatur in °C |
| Karte | `start.Map` (`IHexMap`), nur für Geometrie wie Nachbarn, Abstände und Mittelpunkt |

## 2. Rechenregeln pro Schritt

1. **n** = Anzahl der belegten Nachbarfelder (0–6). Felder außerhalb der Karte zählen als **frei**, dort verliert der Pinguin also Wärme.
2. **e_i** = max(0, cos(θ_i − φ)) für jede der 6 Seiten. θ_i ist die Richtung, in die Seite i zeigt. e_i gibt an, wie stark die Seite im Wind steht: 1 heißt direkt im Wind, 0 heißt im Windschatten.
3. **ΔT** = a·n − Σ_{freie Seiten i} L_i, mit
   **L_i** = b · max(ΔT_air_min, T_ref − T_air) · (1 + c·v·e_i)
4. **T** ← clip(T + ΔT, T_min_crit, T_max_crit)
5. Die Verhaltensregeln (Abschnitt 3) werden mit dem neuen T und ΔT ausgewertet.

ΔT beruht auf den Positionen zu Beginn des Schritts. Das ist der Wärmehaushalt der Stelle, an der der Pinguin gerade steht.

Der Untergrenzwert ΔT_air_min sorgt dafür, dass jede freie Seite T senkt, auch wenn T_air ≥ T_ref ist. Das ist nötig, weil der erlaubte Bereich der Lufttemperatur bis 60 °C reicht.

**Gleichgewicht** ohne Wind: ΔT = 0 bei **n\* = 6L / (a + L)**, mit L = b·(T_ref − T_air).

- Unterhalb von n\* Nachbarn kühlt ein Pinguin ab, oberhalb wärmt er sich auf.
- Kälte und Wind erhöhen L. Dann braucht ein Pinguin mehr Nachbarn, und der Huddle wird dichter.

## 3. Verhaltensregeln

Die Regeln werden der Reihe nach R1 → R4 geprüft. Die erste passende Regel entscheidet. Zusammen decken sie jeden Fall ab:

| # | Wenn | Dann |
|---|------|------|
| R1 | (T_min ≤ T ≤ T_max) ∨ (T < T_min ∧ ΔT > 0) ∨ (T > T_max ∧ ΔT < 0) | **Bleib stehen.** Wohlfühlbereich, oder T entwickelt sich schon in die richtige Richtung. |
| R2 | T > T_max | **Weg von anderen:** siehe unten |
| R3 | T < T_min ∧ n = 0 | **Der Gruppe folgen:** siehe unten |
| R4 | T < T_min ∧ n > 0 | **Windabwärts an den Nachbarn entlang:** siehe unten |

**Vollständigkeit:**

- T im Wohlfühlbereich → R1.
- T > T_max: bei ΔT < 0 → R1, sonst (ΔT ≥ 0) → R2.
- T < T_min: bei ΔT > 0 → R1, sonst (ΔT ≤ 0) → R3 bei n = 0, R4 bei n > 0.
- n = 6 braucht keine eigene Regel. Auch dann werden alle Nachbarfelder bewertet (siehe unten).
- Ein allein stehender Pinguin hat immer ΔT < 0. Bei T > T_max greift für ihn also R1, nie R2.

**Für alle Regeln gilt:**

- **Alle Nachbarfelder auf der Karte werden bewertet, auch die zu Beginn des Schritts belegten.** Die Züge werden in zufälliger Reihenfolge nacheinander ausgeführt. Ein belegtes Feld kann also frei sein, wenn der Pinguin an der Reihe ist. Ob ein Feld wirklich frei ist, entscheidet erst `ApplyFirstAvailableMove`. Das gilt auch bei n = 6.
- Die Nachbarzahl eines Zielfelds beruht auf den Positionen zu Beginn des Schritts und zählt den Pinguin selbst nicht mit.
- In R2–R4 ist stehen bleiben immer die letzte Option. Alle Plätze in `DesiredMoves` dahinter bleiben `null`.
- Gleichstände entscheidet die feste Reihenfolge der Nachbarn, damit Läufe reproduzierbar bleiben.

**R2 im Detail:**

1. Kandidaten sind alle Nachbarfelder (frei oder belegt) mit weniger als n Nachbarn.
2. Sortiert wird aufsteigend nach Nachbarzahl. Danach kommt stehen bleiben.

**R3 im Detail:**

1. Nimm alle **anderen** Pinguine mit Hex-Abstand ≤ r. Dazu liefert `IHexMap.GetCellsInRadius` alle Felder im Radius ohne das eigene Feld, und für jedes wird `occupied.Contains` geprüft (bei r = 10 sind das 330 Felder).
2. Bestimme ihren Mittelpunkt: Mittelwert von Q und R, gerundet auf das nächste Hex-Feld (übliche Hex-Rundung). Die Rechnung gehört in `IHexMap`.
3. Ordne **alle** Nachbarfelder auf der Karte aufsteigend nach Abstand zum Mittelpunkt. Danach kommt stehen bleiben.
4. **Erkundung:** Ist kein Pinguin im Radius, oder liegt der Mittelpunkt auf der eigenen Position, ist das Ziel stattdessen der Kartenmittelpunkt (`IHexMap.Center`). Der Pinguin bewegt sich also vom Rand weg.
5. **Sortierung:** Erst nach Hex-Abstand zum Ziel, dann nach quadriertem euklidischem Abstand (`IHexMap.SquaredEuclideanDistance`), dann nach der festen Nachbarreihenfolge. Es gibt keinen Zufall.
6. **Nie stehen bleiben:** Ohne Nachbarn sind alle Nachbarfelder frei. Stehen bleiben greift also nur, wenn im selben Schritt andere Pinguine alle Felder vorher belegen. Das gilt auch für Felder, die weiter vom Ziel weg liegen. Ein Pinguin auf dem Kartenmittelpunkt hat 6 gleich weit entfernte Nachbarn. Dort entscheidet die feste Reihenfolge, und er läuft trotzdem los.

**R4 im Detail:**

1. **Kandidaten:** ausschließlich Nachbarfelder (frei oder belegt), die
   - windabwärts liegen, also ein positives Skalarprodukt aus Versatz und der Richtung haben, *in die* der Wind weht (φ + 180°). Dafür wird der Hex-Versatz in einen kartesischen Vektor umgerechnet (siehe Entscheidung 12), und
   - an mindestens einen anderen Pinguin grenzen.
2. **Sortierung:** zuerst nach Nachbarzahl absteigend, denn Wärme ist das Ziel. Bei gleicher Nachbarzahl entscheidet die Windkomponente, absteigend.
3. **Rückgabe:** erst die Kandidaten, dann das eigene Feld. Die restlichen Plätze bleiben `null`. Andere Nachbarfelder kommen nicht vor.
4. **Windstille (v = 0):** Es gibt keine Windrichtung. Kandidaten sind dann alle Nachbarfelder mit mindestens einem anderen Nachbarn, absteigend nach Nachbarzahl. Danach kommt das eigene Feld.

**Nebenbedingungen:**

- T_min_crit < T_min ≤ T_max < T_max_crit
- ΔT_air_min > 0

## 4. Parameter und Startwerte

Die Startwerte sind nur ein Ausgangspunkt. Die eigentlichen Werte ergeben sich erst durch die Analyse nach der Implementierung.

| Parameter | Startwert | Wirkung |
|---|---|---|
| T₀ | 36,9 °C | Anfangstemperatur aller Pinguine |
| T_min / T_max | 36,5 / 37,5 °C | Wohlfühlbereich. Ein schmaler Bereich bedeutet viel Bewegung, ein breiter einen trägen Huddle. |
| T_min_crit / T_max_crit | 35,0 / 39,0 °C | Clipping-Grenzen. Bestimmen, wie lange die Erholung nach einer Extremphase dauert (Gedächtnis). |
| T_ref | 37,0 °C | Referenz für den Verlust an freien Seiten |
| ΔT_air_min | 1,0 K | Mindestdifferenz, damit freie Seiten immer kühlen |
| a | 0,006 K/Schritt | Gewinn pro belegter Seite |
| b | 1,5·10⁻⁴ 1/Schritt | Verlust pro freier Seite und Kelvin Differenz zur Luft |
| c | 0,1 s/m | Windeinfluss. Bei 10 m/s verdoppelt sich der Verlust auf der Windseite. |
| r | 10 Felder | Wahrnehmungsradius für R3 |

**Plausibilität bei T_air = −20 °C ohne Wind:**

- L ≈ 0,0086. Daraus folgt n\* ≈ 3,5 Nachbarn.
- **Allein stehend:** ΔT ≈ −0,051 K/Schritt. Ein Pinguin braucht etwa 8 Schritte von T₀ bis T_min.
- **Ganz umschlossen:** ΔT = +0,036 K/Schritt. Ein Pinguin braucht etwa 17 Schritte von T₀ bis T_max.

**Unabhängige Stellschrauben:** Bei konstantem Wetter wirken b und T_ref nur über ihr Produkt L. Eigentlich unabhängig sind daher nur:

- **a/b:** Dichte des Huddles über n\*
- **a/(T_max − T_min):** Reaktionsgeschwindigkeit
- **c:** Unterschied zwischen Windseite und Leeseite, also wie schnell der Huddle wandert
- dazu r und die beiden kritischen Grenzen

**Fest vorgegeben, nicht zu tunen:** v, φ, T_air, Populationsgröße und Kartengröße. Das sind die Szenarien.

## 5. Zielgröße (später festlegen)

Kandidaten für das, was „gut“ bedeutet:

- Anteil der Pinguine im Bereich [T_min, T_max]
- mittlere Abweichung |T − T_ref|
- Kompaktheit des Huddles
- Driftgeschwindigkeit

T und ΔT lassen sich über `StateColumns` und `WriteState` pro Pinguin loggen und anschließend auswerten.

**Hinweis zur Auswertung:** T wird in der Planung aktualisiert, also mit der Position *vor* dem Zug. Der Logger schreibt T aber neben die Position *nach* dem Zug. Geloggtes T und geloggte Position liegen daher immer einen Schritt auseinander.

## 6. Entscheidungen

Abgestimmt am 2026-12-09.

1. **Kein Zufall im Pinguin:** R3 erkundet deterministisch in Richtung Kartenmittelpunkt (siehe R3, Schritte 4–5).
   - In R3 bleibt ein Pinguin ohne Nachbarn nie stehen, solange ein Nachbarfeld frei ist. Das löst auch den Fall eines Pinguins auf dem Kartenmittelpunkt.
   - Im Wohlfühlbereich oder überhitzt bleibt ein allein stehender Pinguin stehen (R1). Allein ist ΔT immer negativ, er fällt also nach wenigen Schritten unter T_min, und dann greift R3.
   - Die Pinguine ziehen also nie aus `_random`. Die parallele Planung mit `Parallel.For` bleibt reproduzierbar.
   - Die Reihenfolge der Zufallszüge ändert sich nicht. Alte Parametercodes spielen dieselben Läufe ab.
2. **Windwinkel:** Laut `Weather.WindDirectionDegrees` gibt der Winkel an, *aus welcher* Richtung der Wind kommt. 0° ist Norden, und der Winkel läuft im Uhrzeigersinn (Kompass in `FrameRenderer`).
   - Die Zuordnung der 6 Hex-Nachbarrichtungen zu den Winkeln θ_i wird einmal in `IHexMap` festgelegt. Annahme: Oben auf der Karte ist Norden. `HexMap.NeighborOffsets` läuft gegen den Uhrzeigersinn ab rechts:

     | Versatz (Q, R) | Richtung | θ_i |
     |---|---|---|
     | (1, 0) | O | 90° |
     | (1, 1) | NO | 30° |
     | (0, 1) | NW | 330° |
     | (−1, 0) | W | 270° |
     | (−1, −1) | SW | 210° |
     | (0, −1) | SO | 150° |

   - Keine Seite zeigt genau nach Norden. Wind aus Norden trifft NO und NW gleich stark.
   - Umgesetzt wird das ohne Winkeltabelle: `IHexMap.NeighborDirections` und `GetCartesianOffset` liefern Einheitsvektoren (Ost, Nord). Die Windexposition ist das Skalarprodukt mit dem Vektor, aus dem der Wind kommt. Das entspricht cos(θ_i − φ).
3. **Keine Konstruktor-Injektion:** Die Karte kommt aus `start.Map`, wie beim Demo-Pinguin. Ohne `Random` braucht der Pinguin keine weiteren Abhängigkeiten im Konstruktor. `PenguinFactory` bleibt unverändert.
   - `GetDesiredMoves` bekommt nur die Belegung als zusätzlichen Parameter (Entscheidung 9). `IPenguin.GetDesiredMoves` ist `internal`, die Änderung bleibt also im BL.
4. **T wird in `GetDesiredMoves` aktualisiert:** Die Nachbarschaft wird nur einmal pro Schritt durchlaufen. Der Seiteneffekt ist unkritisch, weil jeder Pinguin nur seinen eigenen Zustand schreibt. Er wird im XML-`<summary>` dokumentiert.
5. **Neue Pinguinart:** Das Temperaturmodell wird eine neue `PenguinKind` neben `CenterApproachingPenguin`. Die Demo-Pinguine bleiben für Vergleiche und die bestehenden Tests erhalten.
6. **Thermische Parameter sind vorerst Konstanten:** Sie stehen gesammelt an einer Stelle im Code der neuen Pinguinart. Der Parametercode und der Codec bleiben unverändert. Ein Lauf ist über Parametercode und Git-Commit reproduzierbar.
7. **Zielkonflikte:** `ResolveDesiredMoves` löst sie wie bisher mit zufälliger Reihenfolge. Es ist keine Änderung nötig. Das Verhalten wird in der Arbeit erwähnt.
8. **Extreme Windgeschwindigkeiten:** Der Bereich bis 120 m/s bleibt erlaubt, der Windfaktor wird nicht begrenzt. Bei 120 m/s ist der Verlust auf der Windseite 13-mal so groß. Das Clipping bei T_min_crit hält T trotzdem begrenzt. Das gilt als Extremszenario.
9. **Belegung über das bestehende HashSet:** `ISimulationStep[position]` durchsucht alle Positionen und ist bei 3000 Pinguinen zu langsam.
   - `Simulation._occupiedCells` enthält zwischen den Schritten genau die belegten Felder des letzten Frames, also auch während der Planung.
   - Der Pinguin bekommt es als `IReadOnlySet<PenguinPosition>`. Neue Signatur: `GetDesiredMoves(ISimulationStep start, IReadOnlySet<PenguinPosition> occupied, Weather weather)`.
   - Während `Parallel.For` schreibt niemand in das Set, die parallelen Lesezugriffe sind also sicher.
   - Eine dichte Belegungsmatrix wäre schneller, wächst aber mit der Kartengröße (bis zu ~4 GB) und wurde deshalb verworfen.
10. **Gruppenmittelpunkt:** Mittelwert von Q und R, gerundet auf das nächste Hex-Feld. Die Rundung liegt in `IHexMap`.
11. **Regelreihenfolge:** R1 → R4, die erste passende Regel entscheidet (Abschnitt 3). Stehen bleiben ist R1 und steht deshalb zuerst. R2–R4 betreffen nur noch Pinguine, deren T sich in die falsche Richtung entwickelt.
12. **Kartesische Vektoren für R4:** Für die Windabwärts-Prüfung wird der Hex-Versatz in einen kartesischen Vektor umgerechnet und mit dem Windvektor multipliziert.
    - Das ist eine bewusste Ausnahme von der Regel in AGENTS.md, keine kartesischen Koordinaten im BL zu verwenden. Sie gilt nur für die Rechnung. Gespeichert wird weiterhin axial.
    - Die Umrechnung liegt in `IHexMap`, wie alle Geometrie.
13. **Felder im Radius:** `IHexMap.GetCellsInRadius(position, radius, Span<PenguinPosition> cells)` liefert alle Felder auf der Karte mit Hex-Abstand 1 bis radius, ohne das eigene Feld, und gibt die Anzahl zurück (wie `GetNeighbors`).
    - Der Puffer braucht höchstens 3·r·(r + 1) Felder, bei r = 10 also 330. Das passt in einen `stackalloc`.
    - `GetNeighbors` wird darauf umgestellt: `GetCellsInRadius(position, 1, ...)`.
    - **Wichtig:** Für r = 1 muss die Reihenfolge genau der heutigen `NeighborOffsets`-Reihenfolge entsprechen (gegen den Uhrzeigersinn ab rechts). Gleichstände entscheidet die feste Nachbarreihenfolge. Eine andere Reihenfolge würde die Züge des Demo-Pinguins und damit alte Parametercodes ändern. Ein Test sichert das ab.

## 7. Umsetzung (Überblick)

1. **`IHexMap`:** ergänzen, jeweils mit Tests:
   - die Richtungen θ_i der 6 Nachbarseiten
   - den gerundeten Mittelpunkt einer Menge von Positionen (für R3)
   - die Umrechnung eines Hex-Versatzes in einen kartesischen Vektor (für R4)
   - `GetCellsInRadius`, und `GetNeighbors` darauf umstellen (Entscheidung 13)
2. **`IPenguin.GetDesiredMoves`:** Parameter `IReadOnlySet<PenguinPosition> occupied` ergänzen. `Simulation.PlanDesiredMoves` übergibt `_occupiedCells`. Der Demo-Pinguin ignoriert den Parameter.
3. **`PenguinKind`:** neuen Wert und den Fall in `PenguinFactory` ergänzen.
4. **Neue Pinguinart** in `Model/Penguins`, abgeleitet von `Penguin`:
   - Konstanten aus Abschnitt 4
   - `RankMoves` mit der Temperaturrechnung (Abschnitt 2) und den Regeln R1–R4
   - `StateColumns` und `WriteState` für T und ΔT
5. **Tests:** Wärmebilanz für n = 0 und n = 6, jede Regel R1–R4 einzeln, jeder Zweig von R1, belegte Nachbarfelder werden mit bewertet (auch bei n = 6), R4 liefert nur Kandidaten und danach `null`, Windstille in R4, Erkundung am Rand und auf dem Mittelpunkt (läuft los, erstes Feld der festen Reihenfolge), ein überhitzter Pinguin allein bleibt stehen (R1), `GetCellsInRadius` für r = 1 liefert die alte Nachbarreihenfolge.
6. **Doku:** `src/Doc/ai_doc.md` um das neue Verhalten und die Begründungen ergänzen, einschließlich der Ausnahme für kartesische Vektoren.
