# AR ChemLab

An augmented-reality chemistry lab for iPhone and iPad, made for junior-high science lessons.

Students scan a real tabletop and place a virtual lab bench on it. They then build molecules from atoms, add substances and conditions, and watch the reaction happen in front of them. Several devices can share one bench, taking turns to run the experiment while the others watch.

Built with Unity 6, AR Foundation and ARKit.

## Experiments

| # | Experiment | Reaction | What students do |
|---|---|---|---|
| 01 | Making water | 2H₂ + O₂ → 2H₂O | Bond atoms into molecules, load the bell jar, ignite with a spark |
| 02 | Splitting water | 2H₂O → 2H₂ + O₂ | Run an electrolysis cell |
| 03 | Iron and copper sulfate | Fe + CuSO₄ → FeSO₄ + Cu | Weigh before and after, look at the particles under magnification |
| 04 | Neutralisation | NaOH + HCl → NaCl + H₂O | Titrate drop by drop with phenolphthalein and read the curve |
| 05 | Elephant toothpaste | 2H₂O₂ → 2H₂O + O₂ (catalyst) | Add catalyst and dish soap, test the gas with a glowing splint |

A numbered step bar guides each experiment and highlights the next card or button. A score is kept for each run, and past results appear on the History page.

## Shared table

Two or more devices nearby can work on the same bench:

1. One device taps **Host a table** and chooses a reaction.
2. The others tap **Join a table**. They find the same bench on the real table and follow along.
3. Only one person operates at a time:
   - Watchers see who is operating and can tap **Ask for control**.
   - The operator gets a request card and chooses **Give control** or **Not now**.
   - The host can take control back at any time.

Devices connect with Apple's Multipeer Connectivity over Wi-Fi or Bluetooth, so no internet or server is needed. ARKit collaboration data lines the bench up across devices. A joining device may need to be moved around the table for a few seconds before the bench appears.

## Requirements

- **Unity** 6000.3.25f1 with the iOS Build Support module
  - Packages: AR Foundation 6.3, ARKit 6.3, URP 17.3
- **Mac** with Xcode
- **Device**: iPhone or iPad with ARKit support, iOS 15 or later

## Build and run

1. Open the project folder in Unity Hub with Unity 6000.3.25f1.
2. Open the main scene, `Assets/ARChemLab/Scenes/Stage2_ChemLab.unity`.
3. Export the Xcode project. Either:
   - choose **File › Build Profiles**, set iOS, and build to `Builds/Stage1-iOS`; or
   - run `ARChemLab.Editor.Stage2Setup.BuildIOS()` from an editor script, which does the same.
4. Open `Builds/Stage1-iOS/Unity-iPhone.xcodeproj` in Xcode.
5. Under **Signing & Capabilities**, choose your team and, if needed, a unique bundle identifier.
6. Connect the device and press **Run**.

Press **Play** in the editor to try the lab without a device. It uses a simulated tabletop and shows "EDITOR PREVIEW".

## Project layout

```
Assets/ARChemLab/
  Chemistry/      Experiment, molecule, condition and library assets
  Elements/       Element assets (H, O, C, Na, Cl, Fe, Cu, S, ...)
  Scripts/        Runtime code
    Chemistry/    Pure C# rules: definitions, scoring, action log, titration curve
  Editor/         StageNSetup scene builders and iOS build helpers
  Plugins/iOS/    LabPeer.mm (Multipeer Connectivity bridge)
  Scenes/         Stage1_SurfaceDetection, Stage2_ChemLab
  Tests/Editor/   Edit-mode tests
Docs/             Design write-ups for each development phase
```

### Adding a new experiment

Experiments are data. To add one:

1. Create any new elements and substances:
   - Elements: **Create › AR ChemLab › Element**.
   - Substances: **Create › AR ChemLab › Molecule**.
   - Add both to the **Chemical Library** asset, so they appear in the tray.
2. Create the experiment with **Create › AR ChemLab › Experiment**, and fill in its reactants, products, condition and observations.
3. Add the experiment to the `experiments` list on the **AppScreens** and **SharedLab** components in the scene.

Most reactions need no new code. Only a new kind of apparatus needs its own script, such as the titration set or the electrolysis cell.

## Tests

Open **Window › General › Test Runner** and run the **EditMode** tests. They cover the chemistry rules, the shared action log and scoring.

## Documentation

The `Docs/` folder describes how the app was designed and built, phase by phase:

| Doc | Topic |
|---|---|
| Phase 2 | AR surface detection |
| Phase 3 | Virtual lab bench |
| Phase 4 | Data-driven chemistry |
| Phases 5–8 | Experiments 01–04 |
| Phase 9 | UI refinement |
