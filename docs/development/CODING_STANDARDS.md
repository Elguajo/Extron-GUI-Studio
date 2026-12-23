# A change someone else can review

1. Pick one [module](../../GOVERNANCE.md#modules), one sample and one observable outcome. Check existing work before writing a patch. For a new interaction or format rule, agree on the expected result in an issue.
2. Follow nearby C# names, formatting and project boundaries. Keep document validation in Core and native format restrictions in Export. Reuse existing operations across UI, shortcuts and agents.
3. Preserve stable keys, IDs and links. Test rollback for rejected edits. For format changes use [older files](../../desktop/CoreTests/Versions), save to a copy and reopen it. Leave the original intact.
4. Add a [test](TESTING.md) for new behavior or a failing reproduction for a bug. Keep refactoring separate from changes in behavior. Avoid unrelated formatting, generated output and vendor binaries.
5. Review `git diff` and `git diff --check`. Open a focused PR against main with the sample, commands, results and remaining checks. State any dependencies on another patch.

**Working in parallel.** Agree on one writer for a shared file such as `EditorWindow.xaml.cs`. Keep gesture logic in the tool and document operations in Core. For a change to setup, reproduce the documented steps from a fresh checkout and record the SDK and cache state. For website or guide changes, check links, images and the affected pages at phone width.

**Review.** Give the [reviewer](../../GOVERNANCE.md#first-patches-and-review) the commit SHA, one example, the smallest relevant test and any checks you skipped. Distinguish your own checks from another person's or agent's review.

**AI assistance.** You can ask an agent to explain a file, suggest a small test or review a diff. Verify its claims with the checked-out revision. Mention what it did and what you reproduced. Never give it credentials or permission to publish on someone else's behalf. The [owner](../../GOVERNANCE.md#module-responsibilities) decides acceptance and release.
