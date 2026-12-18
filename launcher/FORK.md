# Jirka Store — ArtCraft Launcher fork

This fork is based on https://github.com/storytold/craft-launcher at commit
`6e7a122866591c067344687c45c92f735a1d189b`.
It retains the original source, fonts, licenses and attribution.

`apps/jirka-launcher` builds a native Rust launcher using egui.
`crates/ui-egui/src/jirka.rs` adapts the header, cards, grid and table from
`views.rs`. It uses the original `theme.rs`, `widgets.rs` and bundled fonts
directly. The launcher runs without WinForms and does not use the original logo.

`src/Store.Host` handles the catalog and installations through `Store.Core`.
The launcher exchanges JSON messages over the child process's private stdin
and stdout streams. No server is required. The host checks SHA-256 checksums,
ZIP paths and versions and activates installations atomically. The launcher
loads new apps from the catalog without recompilation.
