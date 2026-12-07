# Keeps the files Unity rewrites every time it opens the project out of `git status` (Prompt 15).
#   Art/Fonts/* SDF.asset : dynamic TMP atlases ("Clear Dynamic Data On Build" is on): Unity empties the atlas / glyph table
#                           on open and build, and glyphs used in play are added again.
#   addressables_content_state.bin : rewritten by every Addressables content build.
# Run once per clone:   powershell -File tools/git-hide-unity-churn.ps1
# To commit a deliberate change to one of them:   powershell -File tools/git-hide-unity-churn.ps1 -Undo
param([switch]$Undo)
$files = @(git ls-files -- 'Assets/_Project/Art/Fonts/*SDF.asset' 'Assets/AddressableAssetsData/Windows/addressables_content_state.bin')
foreach ($f in $files) {
    if ($Undo) { git update-index --no-skip-worktree -- $f } else { git update-index --skip-worktree -- $f }
}
"$($files.Count) files " + $(if ($Undo) { 'visible to git again' } else { 'hidden from git status (skip-worktree)' })
