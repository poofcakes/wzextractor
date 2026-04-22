# WZ Extractor (Mac-friendly CLI)

Small starter CLI for extracting a single MapleStory `.wz` or `.img` file into:

- XML files
- PNG images

## Prerequisites

- .NET SDK 8+
- A `.wz` file to extract

## Dependencies

Runtime/build dependencies:

- .NET SDK 8 (`dotnet`)
- NuGet package: `MapleLib-Core` (resolved automatically by `dotnet restore/build/run`)

Optional dependencies:

- macOS PNG export support: `mono-libgdiplus`
- Python 3 (only needed if you use the optional `wzextract-map-assets` helper script)

### Install (macOS/Homebrew)

```bash
brew install --cask dotnet-sdk@8
brew install mono-libgdiplus
```

Verify:

```bash
dotnet --version
```

## Run

### 1) Direct `dotnet run` (no wrapper)

Run from `WzExtract.Cli`:

```bash
dotnet run -- --input "/path/to/Character.wz" --out "/path/to/output"
```

Or from repo root:

```bash
dotnet run --project WzExtract.Cli -- --input "/path/to/Character.wz" --out "/path/to/output"
```

### 2) Repo wrapper command (recommended)

```bash
./wzextract --input "/path/to/Character.wz" --out "/path/to/output"
```

### 3) All-assets mode (single command for full v62 assets)

Processes `Map.wz`, `Npc.wz`, `Mob.wz`, and `Reactor.wz` from a data folder.

```bash
./wzextract --all-assets --input "/path/to/v62" --out "/path/to/output" --version GMS
```

### 4) Quick start (v62)

Extract all major asset groups from a v62 folder in one run:

```bash
./wzextract --all-assets --input "/path/to/v62" --out "./dump-v62" --version GMS
```

One-time setup:

```bash
chmod +x ./wzextract
chmod +x ./wzextract-map-assets
```

Options:

- `--input <file.wz|file.img>` (required)
- `--out <directory>` (required)
- `--version <GMS|EMS|BMS|CLASSIC|GENERATE|GETFROMZLZ|CUSTOM>` (optional, default `GMS`)
- `--image <name|name.img>` (optional, WZ-only filter for specific IMG names, e.g. `101000000`)
- `--map-assets` (optional, export map asset reference JSON alongside XML)
- `--verbose` (optional, print per-image debug lines)
- `--no-xml` (optional)
- `--no-images` (optional)

### Common command variants

XML only:

```bash
./wzextract --input "/path/to/Item.wz" --out "./dump" --no-images
```

Images only:

```bash
./wzextract --input "/path/to/Item.wz" --out "./dump" --no-xml
```

Single IMG file:

```bash
./wzextract --input "/path/to/230010200.img" --out "./dump"
```

Single image inside a `.wz` (filter by image name):

```bash
./wzextract --input "/path/to/Map.wz" --out "./dump" --image 101000000 --version GMS
```

Map dependency manifest JSON:

```bash
./wzextract --input "/path/to/Map.wz" --out "./dump" --image 101000000 --version GMS --map-assets --no-images
```

All-assets XML only:

```bash
./wzextract --all-assets --input "/path/to/v62" --out "./dump-all-xml" --version GMS --no-images
```

All-assets images only:

```bash
./wzextract --all-assets --input "/path/to/v62" --out "./dump-all-images" --version GMS --no-xml
```

Verbose mode (prints per-image debug lines):

```bash
./wzextract --all-assets --input "/path/to/v62" --out "./dump-all" --version GMS --verbose
```

## Output Layout

Given input `Character.wz`:

- `<out>/Character/xml/...`
- `<out>/Character/images/...`

For `--all-assets`, output will include top-level folders such as:

- `<out>/Map/...`
- `<out>/Npc/...`
- `<out>/Mob/...`
- `<out>/Reactor/...`

## Public Repo Notes

- Large game data and generated outputs are intentionally excluded via `.gitignore` (`62/`, `*.img`, and `test-output*` paths).
- This project currently uses `MapleLib-Core` from NuGet rather than vendoring MapleLib source.
- Do not commit proprietary MapleStory client assets to this repository.

## Notes

- This is an initial scaffold. Some WZ variants may need different `--version` values.
- Image decoding relies on `System.Drawing` through `MapleLib-Core`; if image export fails on macOS, XML extraction should still work and we can swap to a cross-platform image pipeline next.

## License

MIT. See `LICENSE`.
