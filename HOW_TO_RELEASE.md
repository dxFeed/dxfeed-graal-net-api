# How To Release

## Release

A release is the commit `vX.Y.Z` with the version and the heading of `ReleaseNotes.md`, and the tag `vX.Y.Z` on it.
The tag starts the `Release` workflow (`.github/workflows/release.yml`):

1. the notes: the section of the version in `ReleaseNotes.md` (the workflow fails at the start if there is none);
2. the build and the tests of the `CI` workflow on the tagged commit;
3. the tools and the samples (self-contained zips of win-x64, linux-x64, osx-x64 and osx-arm64) and the NuGet package
   `DxFeed.Graal.Net`, strong-named with the key of the secret `DXFEED_SNK_BASE64` of the environment `release`
   (public key token `776250f069ec9557`; without the secret only a draft builds, unsigned), with its symbol package
   `DxFeed.Graal.Net.X.Y.Z.snupkg` (the PDBs, with Source Link to the sources of the tagged commit);
4. the GitHub release with the notes, these files, `SHA256SUMS` and the build provenance attestation
   (`gh attestation verify <file> --repo dxFeed/dxfeed-graal-net-api`);
5. the package and its symbol package on nuget.org, checked against `SHA256SUMS` first, by Trusted Publishing (no
   stored API key: the policy of the nuget.org owner `dxFeed` trusts this repository, `release.yml` and the environment
   `release`; the secret `NUGET_USER` of the environment is the nuget.org profile name of the user who created the
   policy);
6. the documentation on GitHub Pages (https://dxfeed.github.io/dxfeed-graal-net-api/), deployed by the workflow.

Steps 3 and 5 wait for an approval (see [Approval](#approval)).

A failed job can be rerun from the run page of the workflow: the GitHub release is updated and nuget.org skips a
package that is already published. A rerun of step 3 or 5 waits for an approval again.

### Approval

The jobs that read the secrets or publish the package run in the GitHub environment `release` (Settings →
Environments). It holds the secrets `DXFEED_SNK_BASE64` and `NUGET_USER`, admits only the tags `v*.*.*`, and each of
its jobs waits until a required reviewer of the environment approves it. The reviewers are the maintainers who
release, listed in the settings of the environment; the one who pushed the tag may approve the run.

1. `Publish Tools, Samples & NuGet Package` (step 3) waits after the notes and the CI: the approval gives the job the
   signing key.
2. `Publish to nuget.org` (step 5) waits after the GitHub release: check the release and its files before the
   approval, since a package on nuget.org cannot be deleted, only unlisted. The GitHub release is published by then:
   *Reject* stops the push to nuget.org and the documentation, but does not withdraw the GitHub release.

To approve, open the run of the workflow, press *Review deployments*, tick `release` and press *Approve and deploy*;
*Reject* fails the job. A job that is not approved within 30 days fails. The repository admins may also start a
waiting job without the approval of a reviewer.

Only the repository admins may push, move or delete a tag `v*`: the tag ruleset `release tags` of the repository
rejects such pushes of anyone else, so the push of the tag by `scripts/release.py --push` and the deletion of the
tag by `--cleanup` work for the admins only.

`scripts/release.py` (Python 3: `python3 scripts/release.py ...`, `py -3` on Windows) prepares the release:

- sets the version in `version.txt` and `Directory.Build.props` (`Version`; `AssemblyVersion` and `FileVersion`
  without the pre-release part); the NuGet badge of `README.md` shows the latest stable package of nuget.org by itself;
- moves the unreleased items of `release-notes/*.md` to `ReleaseNotes.md` and puts the heading of the version above
  them;
- commits `vX.Y.Z` and tags it.

Run it on `main` with a clean working tree. The tags of the releases up to `3.0.1` have no `v`; from `v3.1.0` on, all
tags are `vX.Y.Z`, as in the other dxFeed Graal APIs. `v3.1.0` is an example below.

### In one command

See what would change (nothing is changed):

```shell
python3 scripts/release.py v3.1.0 --dry-run
```

Release: the commit, the tag, then the branch and the tag are pushed (the tag last, it starts the release). If a push
fails, the script prints how to push the rest or, if nothing is pushed yet, how to undo the commit and the tag:

```shell
python3 scripts/release.py v3.1.0 --push
```

### Step by step

1. Prepare the release locally, without `--push`: the files are changed, committed and tagged.
2. Check the commit (`git show`) and the notes of the release: `python3 scripts/release.py v3.1.0 --notes`.
3. Push the branch, then the tag: `git push origin main && git push origin v3.1.0`.

To undo a release that is not pushed yet: `git tag -d v3.1.0 && git reset --keep HEAD~1`.

### The unreleased items

A pull request with a change that users notice adds its item as `release-notes/MDAPI-NNN.md`, not to
`ReleaseNotes.md` (see `release-notes/README.md`): one item of the top level per file, the other changes as its
nested items. The `Release Scripts & Notes` job of every pull request checks the files.

### Pre-release

`vX.Y.Z-rcN` (also `alphaN`, `betaN`, `preN`) is released the same way: the GitHub release is a pre-release, the NuGet
package `X.Y.Z-rcN` is published, the documentation is not. The next pre-release or the release of the same version
replaces its heading in `ReleaseNotes.md`, so the items added since then join the section.

### Draft

`vX.Y.Z-draftN` is a trial run of the release jobs: only the tag on the current commit, no commit, no change of the
files. The GitHub release is a draft whose notes are the unreleased items and `release-notes/*.md`; the NuGet package
and the documentation are not published. The draft waits for one approval, of `Publish Tools, Samples & NuGet
Package`, and is signed like a release; its `Publish to nuget.org` runs in the environment `release-draft`, which has
no secrets and no reviewers, and pushes nothing. Remove the draft and its tag afterwards:

```shell
python3 scripts/release.py v3.1.0-draft1 --push
python3 scripts/release.py v3.1.0-draft1 --cleanup
```

### Jira

The TeamCity sync of the Native SDK repository releases the Jira version `graal-net-api vX.Y.Z` when the GitHub release
`vX.Y.Z` is published: it resolves the tickets of the version and sends the release mail. Nothing is done by hand.

### Tests of the scripts

```shell
python3 -m unittest discover -s scripts/tests
```

## Update of the Graal Native SDK

1. Set the version of the `DxFeed.Graal.Native` package in `src/DxFeed.Graal.Net/DxFeed.Graal.Net.csproj` and in the
   Graal Native SDK badge of `README.md` (`scripts/tests/test_readme.py` checks that they agree).
2. Vendor the API description of the new SDK for the contract test of the native imports:

   ```shell
   python3 scripts/sdk_api_baseline.py --sdk-repo <clone of dxfeed-graal-native-sdk> --ref <tag or commit>
   ```

   It writes `tests/DxFeed.Graal.Net.Tests/Native/Data/dxfg-api.json`. The SDK refreshes its baseline
   (`scripts/check-api-headers/baseline/dxfg-api.json`) by a commit after the release tag, so take a `--ref` whose
   baseline has the new version in `sdk_version`; the file records the commit it comes from.
3. Run the tests. `SdkContractTest` fails on an import, a callback or an event struct that no longer matches the SDK,
   on a new feature of the SDK and on a new import of the experimental tier: each of them needs a decision, recorded
   in the lists of the test.
