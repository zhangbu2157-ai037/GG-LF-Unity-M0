# Parity probes

`web_multi_formation_probe.mjs` drives the original Web engine with the same
formation used by an ad-hoc native EditMode probe: plant, full roots, one
`sym_amp` / `sym_converter` / `sym_rooter` / `sym_core`, seven `wood_wall`s on
column 6, and 35 `multi_shooter`s in the remaining columns 0–6.

Run from this repository (requires Node and a Web checkout):

```
$env:GG_LF_ROOT='D:\GG-LF'; node Tools\Parity\web_multi_formation_probe.mjs 123
```

Recorded reference result (seed 123): `phase=lost`, `wave=8`, `cleared=7`,
`core=0`, `kills=153`, `leaks=15`, `walls=7`, `placed=35`, `units=46`.
The native Unity EditMode probe for the same formation also ended `lost` at
wave 8 with `cleared=7`, `kills=153`, `leaks=15`, `core=0` (`guard=10780` vs
Web `guard=10741`; 39-tick gate gap after the anchor/spatial corrections).
This confirms that the apparent bot loss is shared by the
Web balance, not a port regression.
