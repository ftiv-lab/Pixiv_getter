## Summary
- What changed?
- Why this change is needed?

## Validation Evidence
- [ ] `dotnet build gui/PixivGetterGui -c Release` succeeded
- [ ] `dotnet test gui/PixivGetterGui.Tests -c Release` succeeded
- [ ] `pytest tests -q` succeeded
- [ ] `python tools/ci/check_i18n_keys.py --repo-root .` succeeded

## Screenshots / Logs (if UI-related)
- Include screenshots, video, or key logs when touching `*.xaml`, startup flow, or dialogs.

## Risk Checklist
- [ ] No hardcoded secrets or token leakage
- [ ] JSON event contract (`type/stage/category/status`) unchanged or intentionally versioned
- [ ] i18n keys added in both `ja.json` and `en.json`
- [ ] Startup/XAML safety considered (no template recursion / invalid template setter)

## Rollback Plan
- Briefly describe how to revert safely if this PR causes issues.
