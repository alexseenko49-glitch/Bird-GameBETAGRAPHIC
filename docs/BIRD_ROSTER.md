# Bird roster: data for the species expansion

Data only; no species here is in the game unless its id is marked "exists". Models come first, gameplay afterwards.

**How sure is a number?** Plain numbers were read from the species' Wikipedia article on 2026-12-22 (a few from the pages listed at the end).
`~` = from general ornithological knowledge, **not checked against a source**: good enough to block out proportions, but compare with
reference photos before finishing a model. Head length = back of the skull to the bill base (feather line), always `~`. Lengths are bill tip to tail tip of a
stretched bird, so a standing bird looks shorter.

## 1. Map from the wish list to ids

| Wish | id | State |
|---|---|---|
| Golden eagle | `golden_eagle` | new |
| Peregrine | `falcon` | exists (playable) |
| Red-tailed hawk | `hawk` | exists (NPC); the spec already is a red-tailed hawk |
| Sparrowhawk | `sparrowhawk` | new |
| Barn owl | `barn_owl` | new |
| Great horned owl | `great_horned_owl` | new (`owl` is a tawny owl, `snowy_owl` exists) |
| Robin | `robin` | exists (NPC) |
| Blue tit / cardinal / goldfinch / blackbird | `blue_tit`, `cardinal`, `goldfinch`, `blackbird` | new |
| Jay (Eurasian) | `jay` | new; `blue_jay` is the American species and stays |
| Great spotted woodpecker | `woodpecker` | exists; the spec mixes hairy and great spotted: make it great spotted when it is converted |
| Mallard / mute swan / cormorant / grey heron / kingfisher | `mallard`, `mute_swan`, `cormorant`, `grey_heron`, `kingfisher` | new |
| Canada goose | `wild_goose` | exists (NPC); the spec already is a Canada goose |
| Raven / carrion crow / magpie | `raven`, `crow`, `magpie` | exist |
| Pheasant / peafowl / puffin | `pheasant`, `peafowl`, `puffin` | new |
| Scarlet macaw / toucan / flamingo / ostrich | `parrot`, `toucan`, `flamingo`, `ostrich` | exist (macaw, toco toucan, greater flamingo) |

## 2. Proposed order for 12 new species (most distinct silhouette first)

| # | id | Why here |
|---|---|---|
| 1 | `grey_heron` | S-neck, dagger bill, stilt legs: nothing like it among the NPCs |
| 2 | `mute_swan` | Longest neck and largest body of the flying birds; knob on an orange bill |
| 3 | `peafowl` | Train and fan crest; unmistakable from any angle |
| 4 | `puffin` | Upright, tiny, huge triangular painted bill |
| 5 | `barn_owl` | Heart-shaped face; a head shape no other species shares |
| 6 | `great_horned_owl` | Ear tufts, massive cat-like head |
| 7 | `kingfisher` | All head and bill, stub tail |
| 8 | `golden_eagle` | Close to `eagle` in outline, but cheap: it reuses the reference eagle's work. First on the wish list, so it may go first |
| 9 | `pheasant` | Half of the bird is tail; ground bird that explodes into flight |
| 10 | `cormorant` | Reptilian neck, hooked bill, wings held open to dry |
| 11 | `mallard` | Flat bill, curled tail feathers; brings life to the lakes |
| 12 | `cardinal` | Crest plus thick cone bill; the small bird with the clearest outline |

Second wave (small or similar outlines, so colour and head shape must do the work): `goldfinch`, `sparrowhawk`, `jay`, `blackbird`, `blue_tit`.

Playable candidates (NPC first): **`puffin`** (would be the only bird that both flies and swims under water), **`barn_owl`** (silent low quartering),
**`kingfisher`** (plunge dive), **`peafowl`** (runner with a display ability). `golden_eagle` plays like `eagle`: offer it as a look, not as a 5th raptor.

## 3. Measurements of the new species (adult; male where the sexes differ)

| id | Total length cm | Wingspan cm | Standing height cm | Mass | Bill cm | Tail cm | Head cm | Tarsus cm | Iris |
|---|---|---|---|---|---|---|---|---|---|
| `golden_eagle` | 66–102 | 180–234 | ~75 | m 3.6 kg, f 5.1 kg | culmen 3.6–5.0; gape ~6 | 26.5–38 | ~9 | 9.4–12.2, feathered to the toes | ~amber to hazel brown |
| `sparrowhawk` | m 29–34, f 35–41 | m 59–64, f 67–80 | ~28 | m 110–196 g, f 185–342 g | ~1.2 | ~14–18 | ~4 | ~5.5, thin | m orange-yellow to orange-red, f yellow to orange |
| `barn_owl` | 33–35 | 80–95 | ~32 | 250–480 g | ~2 visible | 11–12.5 | ~7 | ~6 | blackish brown |
| `great_horned_owl` | 43–64 | 91–153 | ~50 | m 1.2 kg, f 1.6 kg | 3.3–5.2 (culmen 2.1–3.3) | 17.5–25 | ~10 | 5.4–8.0, feathered | yellow |
| `blue_tit` | 10.5–12 | 17.5–20 | ~9 | 11 g | ~0.7 | ~5 | ~2 | ~1.7 | dark brown |
| `cardinal` | 21–23.5 | 25–31 | ~17 | 34–65 g | ~1.8 | ~10 | ~3 (+ ~2.5 crest) | ~2.5 | ~dark brown |
| `goldfinch` | 12–13 | 21–25 | ~10 | 14–19 g | ~1.3 | ~5 | ~2 | ~1.4 | ~dark brown |
| `blackbird` | 23.5–29 | 34–39 | ~20 | 80–125 g | ~2.5 | ~11 | ~3.5 | ~3.4 | ~dark brown, yellow eye ring |
| `jay` | 34–35 | 52–58 | ~25 | ~140–190 g | ~3 | ~15 | ~4.5 | ~4.3 | ~pale blue-white |
| `mallard` | 50–65 | 81–98 | ~35 | 0.7–1.6 kg | 4.4–6.1 | ~9 | ~6 | 4.1–4.8 | ~dark brown |
| `mute_swan` | 140–160 | 200–240 | ~110 neck raised | m 10.6–11.9 kg, f 8.5–9.7 kg | 6.9–9.0 | ~20 | ~9 | 10–11.8 | ~dark brown |
| `cormorant` | 70–102 | 121–160 | ~70 | 1.5–5.3 kg | ~6.5 | ~15 (14 feathers) | ~8 | ~6.5 | deep sea-green |
| `grey_heron` | 84–102 | 155–195 | up to 100 | 1.0–2.1 kg | ~12 | ~16 | ~7 | ~15 | yellow |
| `kingfisher` | 16 | 25 | ~13 | 34–46 g | ~4 | ~3.5 | ~3 | ~1 | ~dark brown |
| `pheasant` | m 60–89, f 50–63 | 56–86 | ~45 | m 1.2 kg, f 0.9 kg | ~3 | m almost 50, f ~20 | ~5 | ~6.5, spur | ~yellow-orange (male) |
| `peafowl` | m 100–120, 200–230 with train; f ~97 | 130–160 | ~95 back, ~115 crest | m 4.1–5.2 kg, f 2.7–4.1 kg | ~4 | true tail ~45, 20 feathers; train to ~150 | ~6 | ~14, spur | dark brown |
| `puffin` | 28–30 | 47–63 | 20 | 0.4–0.65 kg | ~5 long, ~4 deep | ~5 | ~5 | ~2.7 | brown to very dark blue, red orbital ring |

Existing species, for the conversion to the new heads:

| id | Total length cm | Wingspan cm | Mass | Bill cm | Tail cm | Iris |
|---|---|---|---|---|---|---|
| `falcon` | 34–58 | 74–120 | 0.33–1.5 kg | ~2 | 13–19 | ~very dark brown, yellow ring |
| `hawk` | 45–65 | 105–141 | 0.7–1.8 kg | ~2.5 | 19–26 | yellowish when young, reddish brown as adult |
| `robin` | 12.5–14 | 20–22 | 16–22 g | ~1.2 | ~6 | black |
| `woodpecker` | 20–24 | 34–39 | 70–98 g | ~2.6 | ~9 | deep red |
| `wild_goose` | 75–110 | 127–185 | 2.4–6.5 kg | 4.1–6.8 | ~15 | ~dark brown |
| `raven` | 54–71 | 116–153 | 0.7–2.25 kg | 5.7–8.5 | 20–26, wedge | dark brown |
| `crow` | 48–52 | 84–100 | 400–600 g | ~5.5 | ~18, square | dark brown to black |
| `magpie` | 44–46 | 52–62 | m 210–272 g | ~3.5 | 12–28, over half the length | dark brown |
| `parrot` (scarlet macaw) | 84 | ~100–115 | 1 kg | ~7 | over half the length | light yellow |
| `toucan` (toco) | 56 | ~100–120 | 540 g | 17–21 | 14–18 | brown, blue ring in yellow-orange skin |
| `flamingo` | ~120–145 | ~140–165 | 2–4 kg | ~12 | ~15 | ~pale yellow; stands 110–150 cm |
| `ostrich` | – | 200 | m 100–130 kg | 12–14.3 | – | ~brown, eye 5 cm wide; m 210–275 cm tall, tarsus 39–53 cm, two toes |

## 4. Silhouette, plumage, movement

Colours are hex starting points for the vertex colour (sRGB) chosen by eye, not measured.

**`golden_eagle`** – (1) flat crown running straight into the bill, smaller bill than the bald eagle; (2) lanceolate golden hackles on nape and hind neck; (3) heavy
brow ledge, yellow cere and gape reaching under the eye; (4) legs feathered to the toes ("trousers"); (5) wings narrower at the body than in the middle, ~6 deep fingers.
Body `#4A3220`, nape/crown `#B5813A`, wing coverts mixed `#6B4A2C`, tail grey-brown with darker bars and tip, bill `#2E2E33` with bluish base, cere/feet `#E8B81E`.
Walks heavily; soars with wings in a shallow V. Forest, SnowyForest, Plains.

**`sparrowhawk`** – (1) small round head, tiny hooked bill; (2) staring eye with yellow ring under a weak brow; (3) long, thin yellow legs; (4) long square tail with 4–5
bars; (5) short rounded wings. Male back `#5E6E7E`, cheeks and barring below `#C8743C` on `#F2EAE0`; female grey-brown with brown bars. Hops; flap-flap-glide between trees,
surprise attacks. Forest, DeepForest.

**`barn_owl`** – (1) heart-shaped white disc with a thin rust rim, V-ridge between small black eyes; (2) no ear tufts, large head on a slim body; (3) long knock-kneed legs,
white-feathered; (4) short square tail; (5) long, pale, rounded wings. Upperparts `#D9A860` with fine grey `#A9A6A2` clouding and small black/white dots, disc and underparts `#F6F1E8`,
bill pale horn `#E0CDB4`. Slow wavering low flight, hovers. Nocturnal. Plains, Forest edge.

**`great_horned_owl`** – (1) wide-set ear tufts ~5 cm; (2) rusty facial disc with black rim; (3) white throat bib; (4) barrel body, finely barred below; (5) huge feathered feet.
Upperparts mottled `#6E5B47`/`#3B3129`, disc `#B9783F`, bars `#4A3B2E` on `#D9C7AC`, bill and claws `#2B2B2B`. Walks little, direct powerful flight with stiff beats. Nocturnal. DeepForest, SnowyForest.

**`blue_tit`** – (1) round ball body without a visible neck; (2) stubby 7 mm bill; (3) blue cap framed in white; (4) dark line through the eye joining a dark collar; (5) short,
slightly notched tail. Cap/wings/tail `#3F74B5`, back `#7F9A55`, underparts `#EBD34A` with a thin dark belly line, cheeks white, legs blue-grey. Hangs upside down, hops, bounding flight. Forest, DeepForest.

**`cardinal`** – (1) pointed crest; (2) thick coral cone bill; (3) black mask round the bill and chin; (4) long rounded tail; (5) upright, slightly hunched posture.
Male `#C8201E`, back greyer `#96302C`, mask `#151212`, bill `#F0603A`; female buff `#B89A78` with red tinges. Hops; short undulating flights. Forest, SnowyForest (red on snow).

**`goldfinch`** – (1) long, fine, pointed ivory bill; (2) red face, white cheek, black crown reaching down the neck side; (3) broad yellow wing bar; (4) notched black tail with white spots.
Back `#A87C52`, face `#C5202A`, wing `#17171A` with `#F2C81E`, belly white. Clings to seed heads; dancing undulating flight in small flocks. Plains, Forest edge.

**`blackbird`** – (1) long tail raised on landing; (2) slim orange-yellow bill; (3) thin yellow eye ring; (4) horizontal running posture with long legs. Male `#141416` matte, bill `#F2A01E`,
legs dark brown; female `#4A3B2E`, faint streaks on the throat. Runs, stops, listens; hops. Low direct flight, loud alarm. Forest, DeepForest, Plains.

**`jay`** – (1) thick neck and raised streaked forehead; (2) black moustache stripe; (3) blue-black-white barred patch on the wing; (4) broad rounded wings; (5) white rump against a black tail.
Body `#B98A74`, wing patch `#3F8FD6` with fine black bars, primaries black with white panel, bill `#2C2A2A`. Hops; laboured fluttering flight. Caches acorns: fits the acorn item. Forest, DeepForest.

**`mallard`** – (1) flat, wide bill with a slightly raised tip and a nail; (2) round head on a short neck, steep forehead; (3) curled black feathers above the tail (male); (4) boat body floating high.
Male head `#0F5A3A` glossy, white ring, breast `#5B3324`, flanks `#C9C6BF` finely vermiculated, rear black, bill `#C9B834`, legs `#F07A1E`, speculum `#3A3FA8` edged white; female mottled `#8A6B47`. Waddles, dabbles;
fast flight, springs straight off the water. Forest and Plains lakes.

**`mute_swan`** – (1) S-curved neck about as long as the body, bill pointing down; (2) black knob and black triangle to the eye; (3) wings arched over the back when angry; (4) pointed tail; (5) very large, low
floating body. All `#F7F6F2`, warm tint on the crown, bill `#E8702A`, knob/lores `#151515`, legs dark grey. Swims, waddles badly, runs over water to take off; flight with straight neck and singing wings. Forest/Plains lakes.

**`cormorant`** – (1) long bill with a sharp hook, flat forehead; (2) snaky neck, body low in the water; (3) stiff wedge tail used as a prop; (4) stands with open wings to dry; (5) feet far back, all four toes webbed.
Body `#15181C` with bronze scaling `#4A4030` on the wings, yellow gular skin `#E6B23A` with white behind it, legs black. Dives; flies with kinked neck like a goose. Lakes; perches on rocks.

**`grey_heron`** – (1) dagger bill as long as the head and more; (2) S-neck with a kink, folded in flight; (3) long black eyebrow plumes; (4) stilt legs trailing in flight; (5) deeply bowed broad wings.
Back/wings `#8E98A2`, neck `#E6E4E0` with two rows of black streaks, black shoulder patch and flight feathers, bill `#D9A54A`, legs brown. Stands still for minutes, stalks, strikes; slow beats (~2 per second). Lake shores of all regions with open water.

**`kingfisher`** – (1) bill as long as the head, straight; (2) huge head, no neck; (3) stub tail and tiny red feet; (4) white and orange patches behind the eye. Upperparts `#1C7F9E`, back stripe electric `#2FC4F0`,
underparts/ear patch `#D9702A`, throat and neck patch white, bill black (female: orange-red lower half). Sits still, fast low whirring flight, plunge dives. Forest and Plains lakes.

**`pheasant`** – (1) very long pointed barred tail; (2) red wattles around the eye with small ear tufts; (3) white neck ring (ring-necked form); (4) small head on a deep hen-like body.
Male head/neck `#123F35` glossy to purple, ring white, body `#A8541E` copper with black scallops, rump grey-green, tail `#9A7B4F` with black bars; female `#A98B63` mottled. Walks and runs; explodes upwards, then glides. Plains, Forest edge.

**`peafowl`** – (1) train of 100+ feathers with eye spots, folded behind or raised as a 2 m fan; (2) fan crest of bare shafts with blue-green tips; (3) long thin neck; (4) bare white stripes above and below the eye;
(5) long grey legs. Male neck/breast `#1545A8`, back scaled bronze-green `#4E7A3A`, train `#5F8A34` with eye `#1B2F8F` in `#2AA6A0` in `#A8702A`, wings barred buff and black, primaries chestnut; female brown, green neck.
Walks with slow head movements; short heavy flight to a roost. Plains, Forest.

**`puffin`** – (1) triangular bill as deep as the head, grooved; (2) pale disc face with a dark triangle above the eye and a crease behind it; (3) upright on short legs set far back; (4) rosette at the gape;
(5) short narrow wings. Upperparts `#1B1C20`, face `#D8D6D2`, belly white, bill blue-grey `#5C6B78` base, yellow line, red-orange `#E2532A` tip, legs `#F0702A`. Waddles quickly; whirring flight (about 400 beats/min); swims under water with its wings. SnowyPlains/Winter
lake shore (no sea on the maps: a compromise).

## 5. NPC behaviour (`NpcSpeciesDef`)

Counts are per map before the density factor (existing species: 88 birds in total). To keep the bird count and frame cost, reduce `crow` 15→10, `snow_bunting` 16→12,
`wild_goose` 12→8 and `blue_jay` 10→6 when the first wave is added. Defaults apply where nothing is given.

| id | Count | Fly / walk m/s | Skittish / curious | Notice m | GroundTime | Group | HP | Aggression, damage, aggro m | Radius | Extra |
|---|---|---|---|---|---|---|---|---|---|---|
| `grey_heron` | 3 | 9 / 0.8 | 0.8 / 0 | 28 | 0.85 | 1 | 45 | Defensive, 9 | 0.4 | shallow water |
| `mute_swan` | 4 | 16 / 0.8 | 0.15 / 0 | 20 | 0.95 | 2 | 80 | Territorial, 9, 10 m | 0.55 | swims; Defense 0.15 |
| `peafowl` | 3 | 9 / 1.3 | 0.4 / 0.15 | 16 | 0.9 | 3 | 55 | Defensive, 6 | 0.45 | roosts high at night |
| `puffin` | 8 | 18 / 0.9 | 0.45 / 0.3 | 12 | 0.8 | 4 | 25 | Passive | 0.2 | swims |
| `barn_owl` | 2 | 8 / 0.8 | 0.4 / 0 | 14 | 0.1 | 1 | 35 | Defensive, 6 | 0.28 | Nocturnal, PrefersHigh |
| `great_horned_owl` | 2 | 11 / 0.8 | 0.1 / 0 | 26 | 0.05 | 1 | 65 | Hostile (night only), 9, 22 m | 0.38 | Nocturnal, PrefersHigh; Defense 0.12 |
| `kingfisher` | 4 | 13 / 0.3 | 0.75 / 0 | 16 | 0.02 | 1 | 15 | Passive | 0.15 | perches near lakes |
| `golden_eagle` | 2 | 17 / 1.3 | 0.1 / 0 | 35 | 0.1 | 1 | 90 | Defensive, 12 | 0.5 | PrefersHigh; Defense 0.15 |
| `pheasant` | 6 | 14 / 1.6 | 0.85 / 0 | 14 | 0.95 | 3 | 35 | Passive | 0.3 | Alarmist |
| `cormorant` | 4 | 14 / 0.6 | 0.5 / 0 | 18 | 0.6 | 2 | 45 | Defensive, 6 | 0.38 | swims |
| `mallard` | 8 | 16 / 0.8 | 0.5 / 0.2 | 14 | 0.95 | 4 | 35 | Passive | 0.3 | swims |
| `cardinal` | 6 | 10 / 1.0 | 0.6 / 0.1 | 12 | 0.5 | 2 | 20 | Passive | 0.17 | |
| `goldfinch` | 10 | 11 / 0.9 | 0.65 / 0.05 | 12 | 0.6 | 5 | 14 | Passive | 0.14 | |
| `sparrowhawk` | 2 | 15 / 0.8 | 0.3 / 0 | 26 | 0.05 | 1 | 40 | Defensive, 7 | 0.28 | PrefersHigh |
| `jay` | 5 | 11 / 1.2 | 0.7 / 0.1 | 20 | 0.45 | 1 | 28 | Defensive, 4 | 0.24 | Alarmist |
| `blackbird` | 8 | 12 / 1.4 | 0.65 / 0.1 | 14 | 0.8 | 1 | 20 | Passive | 0.19 | Alarmist |
| `blue_tit` | 12 | 9 / 0.8 | 0.45 / 0.25 | 9 | 0.15 | 5 | 12 | Passive | 0.13 | |

## 6. What the code needs before these species can go in

- **Swimming NPCs**: `NpcBird` has no swim state (geese only walk). Mallard, swan, cormorant and puffin need one: rest and forage on unfrozen lakes (`INpcWorld.Lakes`), `BirdLocomotion.Swim`. Heron and kingfisher need shore/lake-side anchors.
- **Nocturnal aggression** for the great horned owl (hostile only at night) is a new rule.
- **Peafowl**: raising the train needs animation support for a fan; without it ship the folded train.
- **Multiplayer**: host and clients spawn NPCs from the same table, so any change to `NpcSpeciesDef.All` or `MapInfo.NpcSpecies` must raise the protocol version.
- **Sound**: no calls exist for any new id (`birds/<id>`); until then use `birds/alarm`-type fallbacks sparingly. Localization: `npc.<id>` in all languages.

## Sources

Wikipedia, species articles: [golden eagle](https://en.wikipedia.org/wiki/Golden_eagle), [sparrowhawk](https://en.wikipedia.org/wiki/Eurasian_sparrowhawk), [western barn owl](https://en.wikipedia.org/wiki/Western_barn_owl),
[great horned owl](https://en.wikipedia.org/wiki/Great_horned_owl), [blue tit](https://en.wikipedia.org/wiki/Eurasian_blue_tit), [cardinal](https://en.wikipedia.org/wiki/Northern_cardinal), [goldfinch](https://en.wikipedia.org/wiki/European_goldfinch),
[blackbird](https://en.wikipedia.org/wiki/Common_blackbird), [Eurasian jay](https://en.wikipedia.org/wiki/Eurasian_jay), [mallard](https://en.wikipedia.org/wiki/Mallard), [mute swan](https://en.wikipedia.org/wiki/Mute_swan),
[cormorant](https://en.wikipedia.org/wiki/Great_cormorant), [grey heron](https://en.wikipedia.org/wiki/Grey_heron), [kingfisher](https://en.wikipedia.org/wiki/Common_kingfisher), [pheasant](https://en.wikipedia.org/wiki/Common_pheasant),
[peafowl](https://en.wikipedia.org/wiki/Indian_peafowl), [puffin](https://en.wikipedia.org/wiki/Atlantic_puffin), [peregrine](https://en.wikipedia.org/wiki/Peregrine_falcon), [red-tailed hawk](https://en.wikipedia.org/wiki/Red-tailed_hawk),
[robin](https://en.wikipedia.org/wiki/European_robin), [great spotted woodpecker](https://en.wikipedia.org/wiki/Great_spotted_woodpecker), [Canada goose](https://en.wikipedia.org/wiki/Canada_goose), [raven](https://en.wikipedia.org/wiki/Common_raven),
[carrion crow](https://en.wikipedia.org/wiki/Carrion_crow), [magpie](https://en.wikipedia.org/wiki/Eurasian_magpie), [scarlet macaw](https://en.wikipedia.org/wiki/Scarlet_macaw), [toco toucan](https://en.wikipedia.org/wiki/Toco_toucan),
[greater flamingo](https://en.wikipedia.org/wiki/Greater_flamingo), [ostrich](https://en.wikipedia.org/wiki/Common_ostrich). Barn owl tail and mass: [The Owl Pages](https://www.owlpages.com/owls/species.php?s=10). Peafowl wingspan: [Birdfact](https://www.birdfact.com/birds/indian-peafowl),
[Animal Diversity Web](https://animaldiversity.org/accounts/Pavo_cristatus/).
