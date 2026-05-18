# PO5-650 Feature Reference (extracted from PredatorSense)

Notes derived from the per-model INI configs that ship with the original
PredatorSense `.appxbundle`. The raw INI files are preserved next to this
document in [`po5-650-original-ini/`](po5-650-original-ini) for posterity
— do not modify them; they're a snapshot of what Acer's app knew about
the PO5-650's capabilities.

## What's supported on the PO5-650

From `Feature.ini`:

| Subsystem | Supported | Notes |
|---|---|---|
| Fan control | Yes | **Three independent fans**: Front, CPU, Back |
| Lighting (RGB) | Yes | Motherboard LED only (`SupportMotherboardLED=1`, `MotherboardLEDType=1`) — no front/left-panel/fan zones |
| Monitoring | Yes | CPU, GPU, System, RAM, Ethernet, WIFI |
| Overclocking | **No** | `Overclocking=0` — Acer explicitly disables OC on this model |
| Mobile companion | No | `Mobile=0` |

Machine type code: `Type=9` (PO5-640 is also `Type=9`; PO3-640 is `Type=8`).

## Implication for our fan-control implementation

The other agent's RE only documented a 2-group fan setter encoding
(`0x100…` for Group 1 = front, `0x200…` for Group 2 = rear). But this
Feature.ini says there's a **third independently-controllable fan** —
the CPU fan, distinct from front and back case fans.

Possibilities:
1. The 2-group encoding is incomplete and there's a third group ID
   (`0x300…`?) for the CPU fan we haven't observed in PredatorSense's
   binary.
2. PredatorSense's "Group 1" actually covers both front case + CPU fans
   (i.e. all fans on the intake/front side), and "Group 2" is the back.
3. The CPU fan is controlled through a different WMI method entirely
   (the EC-level `0xF0` offset for CPU fan in the PO3-640 plugin
   suggests it's a distinct hardware entity).

The discovery dump will help disambiguate — look for any method whose
output enumerates fans, or any property named `*Fan*` on
`AcerGamingFunction` instances.

For v1 our `FanModeEncoding.cs` only writes Group 1 and Group 2. If you
notice the CPU fan staying stuck while front/back change, that's
suspect #2 or #3 above.

## Default lighting state

From `DefaultSetting.ini`: motherboard LED defaults to color `00AEC7`
(Acer cyan), effect type 1 ("static" most likely), 5 visible zones with
identical defaults. These are starting values PredatorSense writes on
first launch — purely cosmetic.

## OC capability table (unused)

From `PredatorSense.ini`:
```
[OC_CPU]  Clock_Normal=4200  Clock_Faster=4450  Clock_Turbo=4700  (MHz)
```
These are the CPU clock targets PredatorSense's OC UI would have
populated. Since `Overclocking=0` in `Feature.ini`, the UI shouldn't
expose them on a PO5-650. They're per-SKU; could matter if we ever wire
up the `APGeAction*` WMI methods (commands 17/18).
