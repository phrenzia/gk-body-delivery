# GK Body Delivery (Graveyard Keeper mod)

A BepInEx 5 plugin that adds a body slot at the left end of the hotbar. Each click delivers one body, just as if the donkey had dropped it off.

* **Same bodies**: quality follows your progress in the story, using the same values the donkey does (souls too, with the Better Save Soul DLC).
* **Same place**: down the mortuary chute once you've repaired the hatch, or outside the mortuary before that.
* **Same bookkeeping**: the game shows its "new body" notice and counts the body. The donkey stays away while your mortuary is full, so delivered bodies can hold him back until you deal with them.
* No carrots needed, and no limit beyond one body per click.
* The slot is greyed out until you've met the donkey, so it can't upset the start of the story.

It sits to the left of the [GK Potions](https://github.com/phrenzia/gk-potions) and [GK Bone Steed](https://github.com/phrenzia/gk-bone-steed) slots when those are installed.

## Install

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64) into the Graveyard Keeper folder and run the game once.
2. Build with `dotnet build -c Release` (set `GameDir` if your game isn't in the default Steam folder). The build copies `GKBodyDelivery.dll` into `BepInEx/plugins/GKBodyDelivery`.
