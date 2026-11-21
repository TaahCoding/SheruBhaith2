# Sheru Bhai: AURA CITY — Unity 6 LTS Prototype

Playable 3D third-person mobile & desktop prototype built for **Unity 6 LTS (`6000.0.23f1`)**, **URP**, and **Unity Input System**. 100% offline with original procedural 3D meshes, materials, and synthesized audio.

## Cloud APK Build (No Local Unity Needed — GitHub Actions)

This project includes `.github/workflows/build-android-apk.yml` powered by **GameCI (`game-ci/unity-builder`)**:

1. Create a new GitHub repository and upload the contents of `SheruBhaiAuraCity/` directly to the repo root (so `Assets/`, `Packages/`, `ProjectSettings/`, and `.github/` are at the top level).
2. In your GitHub repo, go to **Settings → Secrets and variables → Actions** and add:
   - `UNITY_LICENSE` — Your free Unity Personal `.ulf` license file contents (can be generated via GameCI's `unity-request-activation-file` workflow)
   - `UNITY_EMAIL` — Your Unity account email
   - `UNITY_PASSWORD` — Your Unity account password
3. Open the **Actions** tab → select **Build Android APK (Sheru Bhai AURA CITY)** → click **Run workflow**.
4. Once finished (~6–10 minutes), download **`SheruBhai-AuraCity-Android-APK`** from the **Artifacts** section and install the `.apk` on your Android phone.

## Quick Start in Unity Editor (Local PC)

1. Open `SheruBhaiAuraCity` in **Unity Hub** using **Unity 6 LTS (`6000.0.x`)**.
2. Run **`Tools > Aura City > Build Prototype`** to generate and open `Assets/AuraCity/Scenes/AuraCity_Mohalla.unity`.
3. Press **Play** (or run **`Tools > Aura City > Build Android Dev APK`**).

## Controls

- **Keyboard (Unity Editor)**: `W/A/S/D` or Arrow Keys (Walk/Drive), `Space` (Drift), `E` (Start Chase / Tadban), `Esc` (Pause)
- **Android Landscape (Multi-Touch)**: Left-thumb drag/hold steering pad (auto-accelerates) + simultaneous right-thumb **Brake**, **Drift**, and **Tadban** buttons inside a Safe Area HUD.
