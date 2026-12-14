# Unreleased items of the release notes

A change that users notice adds its item of `ReleaseNotes.md` as a file of this directory, not to `ReleaseNotes.md`,
so pull requests do not conflict there:

- the file is named by the ticket, `MDAPI-455.md`, or, for a change without a ticket, with a short name such as
  `graal-sdk-3.19.0.md`;
- it holds one item of the top level in the Markdown of `ReleaseNotes.md`; the other changes of the ticket are its
  nested items, not more items with the same ticket (the release script and its tests reject such a file):

  ```markdown
  * **\[MDAPI-455]\[.NET]** Short description of the change.
      * A detail.
  ```
- a performance change is described by what does not depend on the machine: the complexity (O(n log n) instead of
  O(n²)), the work that is no longer done (allocations, copies, boxing, calls per event), or a ratio measured on the
  same machine; not by times such as "20 ms instead of 3 s", which hold only for the machine they were measured on.
  The measurements belong in the pull request.

A release or a pre-release moves the items under the heading of the version in `ReleaseNotes.md` and removes the
files (see `HOW_TO_RELEASE.md`), in this order: the items marked `**\[BREAKING]**` (at the top level), then the
files named by a ticket, the newest first, then the others by name. A trial release (`vX.Y.Z-draftN`) shows them as
the notes of its draft GitHub release.
