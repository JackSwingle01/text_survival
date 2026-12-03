# #522: stackIcon by category

Hypothesis:
- Changes: App/wwwroot/util.js (stackIcon), main.js, Host ViewBuilder (find category)
- Affects: pack stack icons and forage find icons
- Stays green: node page tests, Host.Tests
- First red: page.test.mjs stackIcon test fails on missing export

Revised: forage finds carry no tinder category, so tinder finds would show the sticks icon → FindDto.Category now uses the pack's StackKind (tinder or category), with a cat-tinder colour.
Revised: hide, bone and charcoal had their own icons by name, a category cannot tell them from other materials → they now show the materials icon.
Follow-up: ui/hide, ui/bone and ui/charcoal icons are no longer used by stacks; Jack to decide whether to delete them or keep them for a finer rule than category.
Revised (review): hide, bone and charcoal lost their icons, which the issue forbids → stackIcon(category, resource) looks the resource id up exactly first (Hide, ScrapedHide, CuredHide, MammothHide, Bone, Charcoal; the DTOs carry `resource` as the enum name), then the category, then materials.
