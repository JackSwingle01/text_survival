# #535: Make any-of choices

Hypothesis:
- Changes: Make.Prefer (Activity.cs) from one Resource to a list, one per any-of input; Making.Alternatives, the Offer variants and TakeMaterials (Make.cs); SampleWorld and the save fixture
- Affects: the torch's variants (one input, one choice); the saved shape of Make inside Doing
- Stays green: MakeTests, SaveTests, the fast suite
- First red: a two-input test (ground_stone_axe) fails on offering one variant set for the first input only

Revised: TakeMaterials takes the first alternative's form when it covers, so a preferred sinew was ignored while plant fibre sufficed → a preferred resource that covers its input now decides the form
Revised: Sim.Step leaves a Make no Doing (only work sessions are held) → SampleWorld sets a held Doing by hand beside Making.Begin
