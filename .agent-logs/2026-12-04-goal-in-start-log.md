# State the goal in the start log (#683)

- Hypothesis: a second LogDto in `GameHost.NewGame` gives the goal as the log's second line on page and CLI; the page's start screen header gets the same sentence.
- Test: `CliTests.The_opening_line_and_the_status_come_first` now checks the line after the opening line (failed before the change would have been the first line's neighbour; added with the change).
- Ran `dotnet test rebuild/Web/Host.Tests -c Release`: 123 passed. Sim untouched, so the Sim fast suite was not run.
