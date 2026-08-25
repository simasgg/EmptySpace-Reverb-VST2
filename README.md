# EmptySpace

A stereo algorithmic reverb **VST2 plugin** for 64-bit Windows — FL Studio and any other 64-bit VST2
host. Two switchable reverb engines, a dark-voiced factory preset set, and a custom instrument-panel
editor. Written in C# on .NET 10 with [VST.NET 2](https://github.com/obiwanjacobi/vst.net).

![The EmptySpace editor](docs/editor.png)

---

## Download

Get **`EmptySpace-<version>-Setup.exe`** from the
[**Releases page**](https://github.com/simasgg/EmptySpace-Reverb-VST2/releases).

1. **Close FL Studio** if it's open.
2. Run the installer you downloaded.
3. Open FL Studio → **Options** → **Manage plugins** → **Find installed plugins**.
4. **EmptySpace** appears under **Effects** — drag it onto a mixer track.

No other downloads are needed. The installer bundles and silently installs the two Microsoft
components the plugin depends on (the **.NET 10 Desktop Runtime** and the **Visual C++ runtime**)
only if your PC doesn't already have them, and it installs to
`C:\Program Files\Common Files\VST2\EmptySpace` — a folder FL Studio already scans, so there's no
search path to configure.

> **"Windows protected your PC"** — the installer isn't code-signed yet, so SmartScreen may warn on
> first run. Click **More info** → **Run anyway**, or use the portable zip instead.

A **portable zip** (`EmptySpace-<version>-VST2-portable.zip`) is published alongside it for manual
installs; with it you install the two prerequisites yourself. To remove the plugin: **Settings** →
**Apps** → **EmptySpace** → **Uninstall**.

### Requirements

| | |
|---|---|
| OS | 64-bit Windows 10 or newer |
| Host | Any **64-bit VST2** host (developed against FL Studio). 32-bit hosts are not supported. |
| Runtime | .NET 10 Desktop Runtime (x64) + VC++ 2015–2022 Redistributable (x64) — **installed for you** |
| Channels | Stereo in → stereo out |

---

## The controls

Fourteen parameters, all host-automatable. The editor polls them every 33 ms, so automation drawn in
the host moves the knobs live, and every knob gesture is reported back to the host so automation
records.

### Main

| Knob | Host parameter | Range | Default | What it does |
|---|---|---|---|---|
| **DECAY** | `Size` | 0–100 % | 50 % | Tail length / room size. The big ticked dial. |
| **MIX** | `Mix` | 0–100 % | 30 % | Dry/wet balance. |
| **PREDELAY** | `PreDelay` | 0–200 ms | 10 ms | Gap before the reverb starts — separates the tail from the source. |

### DAMPING — how the tail loses energy

| Knob | Host parameter | Range | Default | What it does |
|---|---|---|---|---|
| **HIGH** | `Damping` | 0–100 % | 50 % | High-frequency absorption inside the tank. Higher = darker tail. |
| **BASS** | `Bass` | 0.25×–4.00× | 1.00× | Low-band decay multiplier below 500 Hz. Under 1× thins the low tail; over 1× lets it ring on. |

### SHAPE — the density and stereo of the tail

| Knob | Host parameter | Range | Default | What it does |
|---|---|---|---|---|
| **DIFFUSE** | `Diffuse` | 0–100 % | 75 % | Scales the diffusion stages of both engines. **75 % is the classic voicing exactly** — below it, echoes become discrete; above it, smearier. |
| **WIDTH** | `Width` | 0–100 % | 100 % | Stereo spread of the wet signal, 0 % = mono. |

### EQ — tone shaping on the wet output only

| Knob | Host parameter | Range | Default | What it does |
|---|---|---|---|---|
| **HIGHCUT** | `HighCut` | 1 kHz–20 kHz, or **Off** | Off | Low-pass on the wet signal. Off is an exact bypass, not a 20 kHz pole. |
| **LOWCUT** | `LowCut` | 20 Hz–1 kHz, or **Off** | Off | High-pass on the wet signal — clears room for bass. Off is an exact bypass. |

Both cuts apply to **either** engine. Both defaults are true bypasses, so the EQ section cannot
colour the sound until you move it.

### MOD — the plate's tank LFO *(plate engine only)*

| Knob | Host parameter | Range | Default | What it does |
|---|---|---|---|---|
| **RATE** | `ModRate` | 0.1–10 Hz (log) | 1.00 Hz | Modulation speed. |
| **DEPTH** | `ModDepth` | 0.00–2.00 ms | 0.40 ms | Modulation excursion. At 0 the tail is static and can sound metallic. |

These two knobs and the LFO switch **dim and go inert** when the Freeverb engine is selected, which
ignores them.

### Switches

| Switch | Host parameter | Options | Default | What it does |
|---|---|---|---|---|
| **ENGINE** | `Mode` | Plate / Freeverb | Plate | Picks the reverb algorithm. Switching **crossfades over ~40 ms** — both engines keep a live tail, so an A/B never clicks or drops the reverb. |
| **LFO** | `ModShape` | Sine / Drift | Sine | Tank LFO shape. *Sine* is the classic cyclic dual-sine movement; *Drift* is a seeded random wander — slower, less periodic, no audible cycling. |
| **FREEZE** | `Freeze` | Off / On | Off | Holds the tail indefinitely — an infinite sustain pad. Works on both engines and stays live under Freeverb. |

### PRESET

The name field at the top opens the six factory voicings; the ◀ ▶ arrows step through them with
wrap. Presets are a **UI macro with no hidden state**: picking one writes all fourteen values through
the normal parameter path, so the host records it as automation and the glide machinery absorbs the
jump. The displayed name is *derived* from the live values each tick — tweak any knob and it reads
**Custom**; reload a project and it re-labels itself correctly.

| Preset | Decay | Pre-delay | High cut | Character |
|---|---|---|---|---|
| **Default** | 50 % | 10 ms | Off | The parameter defaults — selecting it is a factory reset. |
| **Cathedral** | 95 % | 45 ms | ≈3.3 kHz | Huge and slow, drifting LFO, very dark. |
| **Hall** | 80 % | 25 ms | ≈4.5 kHz | Big but controlled — the general-purpose large space. |
| **Long chamber** | 70 % | 15 ms | ≈3.9 kHz | Dense and narrow-ish (90 % width), drifting. |
| **Rich chamber** | 60 % | 12 ms | ≈5.2 kHz | Maximum diffusion, lifted bass decay — thick and warm. |
| **Short ambience** | 25 % | 5 ms | ≈5.2 kHz | A room, not a reverb — placement without wash. |

Every non-Default row deliberately pins the wet high cut low and keeps in-loop damping high, so the
tail sits *behind* the dry signal rather than glittering over it.

---

## The two engines

**Plate** *(default)* — a **Dattorro** figure-of-eight plate: input diffusers feeding a modulated
tank of delays and all-passes, with a bass shelf in the loop. Fast-building, dense, chorused, dark
and lush. This is the engine the mod section and most presets are built around.

**Freeverb** — the classic **Schroeder–Moorer** design (parallel comb filters into series all-passes).
Sparser, more obviously "digital", and cheap. Kept as a switchable voice because it does a
distinctly different, more vintage thing.

Both engines expose the same thirteen sound parameters, so switching is a pure timbre change — no
re-dialling.

---

## Under the hood

- **The DSP is a standalone, host-free library** (`EmptySpace.Dsp`) with no VST or UI references, so
  the algorithms are unit-testable and render identically inside or outside a DAW.
- **The audio path never allocates.** Every buffer, LFO and filter is sized in `Prepare`, off the
  audio thread. The test suite asserts `Process` allocates **exactly 0 bytes** and that output is
  **block-size-invariant** — for both engines — so there are no GC dropouts and no render≠playback
  drift.
- **Denormals are flushed** in every feedback path, so silence doesn't spike the CPU.
- **Parameter changes glide** where a jump would be audible: output gains, mod depth, LFO shape blend
  and diffusion ramp over ~20 ms; the engine crossfade over ~40 ms. Decay, damping, mod rate and the
  EQ cutoffs apply immediately, since they reshape the tail without a discontinuity.
- **Both engines run at once** and are crossfaded by the Mode control. That costs roughly 2× the
  reverb CPU, bought deliberately: it's what makes engine switching click-free with both tails alive.
- The editor is **owner-drawn WinForms** — a monochrome dark instrument panel, no hue anywhere,
  954×430 — running on the UI thread only, never touching the audio path.

---

## Building from source

Requires the **.NET 10 SDK**. The plugin is **x64-only** (it wraps native code), so always pass
`-p:Platform=x64` — a plain `dotnet build` defaults to AnyCPU and fails on it.

```bash
# Build the plugin -> bin/x64/Debug/net10.0-windows/deploy  (the folder a host loads)
dotnet build EmptySpace.Plugin/EmptySpace.Plugin.csproj -c Debug -p:Platform=x64

# Unit tests (DSP)
dotnet test EmptySpace.Tests/EmptySpace.Tests.csproj

# Verify a build actually loads, without a DAW
.\tools\Test-PluginLoad.ps1

# Render reverb to WAV without a DAW
dotnet run --project EmptySpace.TestHarness -- input.wav out.wav
dotnet run --project EmptySpace.TestHarness -- --freeverb input.wav out.wav
dotnet run --project EmptySpace.TestHarness -- --preset Cathedral input.wav out.wav

# Run and debug the GUI in a plain window, no DAW
dotnet run --project EmptySpace.EditorPreview -c Debug -p:Platform=x64

# Build the release artifacts into dist\  (needs Inno Setup 6)
.\build-release.ps1
```

### Project layout

| Project | What it is |
|---|---|
| `EmptySpace.Dsp` | Pure DSP — both engines behind `IReverbEngine`, shared filters, the preset table. No VST or UI dependencies. **The audio algorithms live here.** |
| `EmptySpace.Plugin` | The VST.NET plugin: parameter/buffer adapter plus the custom WinForms editor. Produces the loadable `deploy/` folder. |
| `EmptySpace.TestHarness` | Console: WAV in → reverb → WAV out, for fast DSP iteration without a DAW. |
| `EmptySpace.EditorPreview` | Hosts the editor in a plain window so the GUI can be clicked and debugged in the IDE. |
| `EmptySpace.Tests` | xUnit tests for the DSP, including the allocation and block-size-invariance guards. |
| `installer/`, `tools/` | Inno Setup script for the installer; the no-DAW plugin load check. |

---

## Known limitations

- **VST2 only** — no VST3 or CLAP build. Note that Steinberg stopped issuing VST2 SDK licences in
  2018, which constrains how a VST2 plugin can be distributed.
- **Windows x64 only.** The plugin wraps native code and boots the .NET runtime through VST.NET's
  interop bridge; there's no macOS, Linux or 32-bit build.
- **The runtime can't be bundled into the plugin folder.** VST.NET's bridge starts .NET through
  `ijwhost`, which rejects self-contained configurations and resolves the runtime from the
  machine-wide install — hence the installer.
- **The installer is unsigned**, so SmartScreen warns on first run.

## Credits

- [VST.NET 2](https://github.com/obiwanjacobi/vst.net) by Jacobi Software — the managed VST2 framework.
- **Freeverb** (Schroeder–Moorer) — public-domain reference implementation.
- Jon Dattorro, *"Effect Design Part 1: Reverberator and Other Filters"* (1997) — the plate design.
- VST is a trademark of Steinberg Media Technologies GmbH.
