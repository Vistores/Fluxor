# Fluxor 0.3.0 · Layer Studio

**Draw a gesture once. Compare two looks side by side.** Studio lets you replay a movement, tune each layer separately and see what changes before you apply it to your desktop.

![Studio showing the same gesture in two colors](https://raw.githubusercontent.com/Vistores/Fluxor/v0.3.0/docs/screenshots/studio.png)

### Try it

1. Open **Library** and pick Silk, Frost, Brush Trail, Basic, Firefly, Glow or Ripple.
2. Open **Studio**. Add a second layer and replay your own movement in **A/B**.
3. Save a profile for a specific app, monitor or frame-rate target.

The new library preserves your search when switching effects. The preview slows down when inactive, and the stroke renderer reuses geometry calculations. English and Ukrainian are included.

### Downloads · Windows x64

- **Fluxor-Setup-v0.3.0.exe**: recommended installer.
- **Fluxor-v0.3.0-win-x64.zip**: extract everything, then run `Studio\Fluxor.App.exe`.
- **SHA256SUMS.txt**: checksums for both builds.

Both builds include .NET 10. **No external add-ons are bundled.** The source archives below are for developers.

### Before upgrading

Exit the old version from the tray. Settings are separate; legacy `.fluxorprofile` files and older DLL interfaces are not compatible. Version 0.3 supports layer packs (`.fluxorpack`) and trusted 0.3 plugins. A hidden system cursor or exclusive fullscreen mode can prevent the overlay from appearing.

[Fluxor on itch.io](https://dokzya.itch.io/fluxor) · [Source and build instructions](https://github.com/Vistores/Fluxor/tree/v0.3.0)
