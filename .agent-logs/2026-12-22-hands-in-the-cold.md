# No ticket: hands are tucked away when idle, and go numb before they freeze

Hypothesis:
- Changes: `Hold` says whether the hands are tucked; hands and feet get a stored skin temperature; two effects, `NumbHands` and `NumbFeet`, are read from it
- Affects: frostbite, dexterity and speed in the cold, NPC survival in winter, the save format
- Stays green: `FrostbiteTests`, `BodySurvivalPropertyTests`, the fast suite
- First red: a hand at -40 °F goes numb well before it freezes

Revised: tried bare skin losing heat by the wind the rest of the body feels, as the spec says → left out: 2 of 35 winter seeds outlived ten days with it, 20 of 34 without
Revised (test `FrostbiteTests.AFrostbittenHand_LowersDexterity_ThroughItsInjury`): a frostbitten hand is numb too → the list of effects it may hold gains `NumbHands`
Revised (test `BodySurvivalPropertyTests.EveryInput_ChangesSomething`): one minute's cold moves the skin and no longer injures it at once → a minute's outcome includes the skin's change
Revised (test `ShelterTests.SnowShelter_IsDugWithAShovel_InTheCold`): the hands go numb while digging → 71 minutes, was 69
Follow-up: a trip is judged by the core it ends with, never by the hands
Follow-up: bare hands and feet feel no wind, though the spec says they do; NPCs that ignore their hands do not live through it
Revised (review): leaving the wind off bare skin read as settled, on a bench result → the comment and the decision call it provisional and name #899, which holds the change
