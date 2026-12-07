# Solitaire Bliss

> **FIND YOUR MOMENT OF BLISS. CLASSIC KLONDIKE SOLITAIRE**

A responsive 2D Klondike Solitaire game built with **Unity 6** and **WebGL** as part of the **Industrial Logic Magic** browser arcade.

---

## Play Live

- **Play Solitaire Bliss:** [https://games.industriallogicmagic.com/isolitaire/](https://games.industriallogicmagic.com/isolitaire/)
- **Industrial Logic Magic Games Portal:** [https://games.industriallogicmagic.com/](https://games.industriallogicmagic.com/)

---

## Features & Controls

- **Classic Draw-1 Klondike Rules:** Fisher-Yates 52-card shuffle, 7 Tableau columns, 4 suit Foundations (Ace to King), and exact-order Waste-to-Stock recycling.
- **Smooth Drag-and-Drop:** Drag single cards or valid alternating-color sub-stacks with elevated sorting order, hover drop-target highlights, and smooth bounce-back on invalid drops.
- **Quick Moves:** Double-click (or right-click on desktop) any exposed Waste or Tableau card to send it straight to its Foundation.
- **Unlimited Undo (`Ctrl+Z` / `Cmd+Z`):** Command-pattern move history (`MoveCommand`) accurately reverses card moves, exposed card flips, Stock draws, and Waste recycles.
- **Auto-Complete & Victory Modal:** Appears once Stock/Waste are empty and all Tableau cards are face-up, smoothly animating remaining cards to Foundations and displaying Final Score, Total Moves, and Time Taken.
- **Responsive Desktop & Mobile WebGL:** Dynamically scales `1920×1080` HUD and camera framing across 16:9, 16:10, and mobile landscape viewports with native touch input (`Touchscreen.current.primaryTouch`).

### Scoring
| Action | Points |
| --- | --- |
| Card to Foundation | `+10` |
| Waste to Tableau | `+5` |
| Reveal Face-Down Tableau Card | `+5` |
| Foundation back to Tableau | `-15` |

---

## Tech Stack & Project Structure

- **Engine:** Unity `6000.5.1f1` (URP 2D, `com.unity.inputsystem`, `com.unity.ugui` / TextMeshPro)
- **Core Scripts:**
  - `Assets/Scripts/GameManager.cs` — Deck, deal, Klondike rules, scoring, Auto-Complete, win detection, and camera framing
  - `Assets/Scripts/CardInputHandler.cs` — Unified Mouse + Touch drag/click/double-click/right-click & `Ctrl/Cmd+Z` input
  - `Assets/Scripts/MoveCommand.cs` — Command-pattern Undo history record
  - `Assets/Scripts/SolitaireUIManager.cs` — Responsive `1920×1080` HUD, Auto-Complete button, and Victory Modal
  - `Assets/Scripts/Card.cs` — Card identity, face/back sprites, and flip animation
