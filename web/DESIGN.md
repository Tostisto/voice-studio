# Design

The look of Voice Studio, Voice Lab and Voice Trainer. They are three separate sites that share everything
in `shared/`. There are no stylesheets of their own.

## Rules

1. **Black, white and grey.** The primary button is ink on paper. Blue (`--accent`) marks focus, progress and
   the playhead, red (`--record`) only the microphone, amber (`--warn`) only a problem.
2. **The system font.** `system-ui`, one family for everything. Size and weight make the hierarchy. No font files.
3. **Native controls.** `<select>`, `<dialog>`, `<details>`, range and checkbox, styled lightly. No component library.
4. **One thing at a time.** A list on the left where there is something to come back to, the work in the middle,
   writing at the bottom. No switch between the apps.
5. **Few boxes.** Space groups things. Only fields, dialogs and menus have an edge.
6. **Icons mark a main action, or replace a word that would repeat in every row:** play, download, delete.
7. **Plain words.** Sentence case, short sentences, no long dashes or semicolons. A button says what happens. Help only where someone would otherwise stop.

## Between the apps

An app leads to another only where the work does: a finished voice carries **Open in Studio**, which opens
Studio with that voice chosen (`?voice=`). Each page keeps where you were in the address, and for the next visit
(`shared/remember.ts`). Studio remembers only the last script.

## Behaviour

- **Audio.** One take plays at a time (`shared/player.ts`). In the Lab, Space plays.
- **Waiting.** A list has a skeleton of its own shape, a working button says so, a long job says how far it is.
  Nothing else on the page is blocked.
- **Motion** answers an action and shows what changed. Short, one easing (`--ease`), none under
  `prefers-reduced-motion`.
- **Dark and small.** Every colour is a `light-dark()` token in `shared/styles.css`. On a phone the list folds
  away, controls grow and the writing stays at the bottom.
