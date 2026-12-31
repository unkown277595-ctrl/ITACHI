---
RetryCount: 0
Version: 1.0.0
LastReviewer: Froggy
---

# SPEC: ITACHI power, loyalty, C: drive clean and On/Off switch

Project root: `E:\ITACHI-src` (Windows, Git Bash, .NET 10)

## Goal

Make ITACHI more useful and more loyal to the owner. Fix weak answers. Let it use the owner's apps and clean the C: drive. Add a setting for this. Add "Itachi Off" and "Itachi On".

## Requirements

1. **On/Off switch**
   - The owner says or types "Itachi Off" (also "itachi band karo", "turn off itachi"). ITACHI goes quiet and hides. It stops speaking, stops pop-ups, and ignores other requests while off.
   - The owner says or types "Itachi On" (also "itachi chalu karo", "turn on itachi"). ITACHI comes back and answers again.
   - The state is saved in the setting `itachi.on` (default `true`), so it survives a restart.
   - Works for typed, scratchpad and voice requests. `Router.Read` also returns `itachi.on` / `itachi.off`.

2. **Setting option**
   - Settings window, Behaviour page, gets a switch "ITACHI is on" (key `itachi.on`).
   - Settings window, Behaviour page, gets a switch "Let ITACHI clean the C: drive" (key `disk.allow`, default `true`). Off means the disk clean tool refuses.

3. **Apps and clean C: drive**
   - New tool `app_list`: lists installed apps from the Start menu so ITACHI can open any of the owner's apps by name (with `app_open`).
   - New tool `disk_usage`: shows fixed drives with total and free space.
   - New tool `disk_clean`: scans old temporary files (older than 24 hours) in the user Temp, LocalAppData Temp and Windows Temp folders. `recycle` or `all` also empties the Recycle Bin. Never touches documents, photos, downloads, installed programs or files newer than 24 hours.
   - Capability `disk.clean` is `Risk.Irreversible` in the Guardian, so the owner approves each clean. Locked files are skipped. It reports the number of files removed and the space freed.
   - When `disk.allow` is false the tool returns NOT DONE.

4. **Loyalty and answers**
   - Assistant and voice personas say ITACHI is loyal to the owner first: their goals, privacy and wishes come first.
   - Persona tells ITACHI to be resourceful: try another way when one tool fails, do not refuse a harmless request, use the owner's PC through tools, and never claim to be powerless.
   - Deep tool loop gets 16 steps (Pilot mode gets 32), up from 10 and 24.
   - Existing answer checks stay: claims without action are caught, failed tools are reported plainly, language matching stays.

5. **Constraints**
   - Change source only in `E:\ITACHI-src`. Do not touch `E:\ITACHI`.
   - No secrets, data, models or dist in git.
   - Build and focused tests must pass.

## Tests

- `CommandTests`: "Itachi off" -> `itachi.off`, "Itachi on" -> `itachi.on`, "turn off itachi" -> `itachi.off`.
- `ServiceTests.Itachi_off_goes_quiet_and_on_brings_it_back`.
- `ServiceTests.Cleaning_the_C_drive_asks_first_and_removes_only_old_temp_files`.
- Existing focused tests still pass: `dotnet test --filter "FullyQualifiedName~ServiceTests|FullyQualifiedName~CommandTests"`.
