# #739: Ratchet: comments — Map.cs, Memory.cs

Hypothesis:
- Changes: comments in rebuild/Sim/Land/Map.cs and rebuild/Sim/Minds/Memory.cs; two entries off OverCommentLimit
- Affects: no behaviour
- Stays green: CommentHygieneTests, fast suite
- First red: SimComments_StayUnderTheRatchet fails on "is at N%, under the limit" once entries leave the list, until comments are trimmed

Revised: a line-number trim script removed code lines (Danger property, DiscoveryText header) → restored both; diff checked to remove only comments and blank lines.
