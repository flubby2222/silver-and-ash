# Archiv: rote Augen des Armbrust-Skeletts in der Ankündigung (#334)

`CrossbowSkeletonViews.cs.txt` ist unverändert `src/SilverAndAsh.Game/Rendering/CrossbowSkeletonViews.cs` vom Stand `bfec9535`
(Branch `feat/skelett-334`), als `.txt`, damit sie niemand baut.

**Was darin steckt:** In der Haltung „Ankündigung“ des Ausstellungsraums trug der Schädel das Bild mit roten Augen
(`crossbow_skeleton_announce.png`), die Kisten-Figur leuchtende rote Klötzchen. Im Kampf gab es das rote Leuchten schon nicht mehr.

**Warum ersetzt:** Mit dem Konter (#1087) zeigt jeder Gegner stattdessen kurz vor dem Angriff einen Stern in den Augen
(Urteil des Menschen vom 2026-12-26).

**Was jetzt gilt:** `CounterWindow` (Regel), `CounterStar`, `EnemyEyes.CrossbowSkeleton` und `CounterStarView` (Bild). Das Bild mit
roten Augen liegt weiter unter `assets/`, das Spiel lädt es nicht mehr.
