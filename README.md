<div align="center">

# ITACHI

**A personal AI assistant for Windows that you talk to or type to**

[![Release](https://img.shields.io/github/v/release/techgptoffical/ITACHI)](https://github.com/techgptoffical/ITACHI/releases/latest)
[![Build](https://github.com/techgptoffical/ITACHI/actions/workflows/build.yml/badge.svg)](https://github.com/techgptoffical/ITACHI/actions/workflows/build.yml)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)

### [Download the installer](https://github.com/techgptoffical/ITACHI/releases/latest)

![The ITACHI cockpit, with demo data](docs/images/cockpit.jpg)

</div>

ITACHI plans your day, remembers what you tell it, explains things with pictures, finds and opens files and apps, can press buttons for you, and shows it all in a glass cockpit over your desktop.

**Contents:** [What it does](#what-it-does) · [Eye modes](#eye-modes) · [Tools](#tools) · [Install](#install) · [Give it an AI](#give-it-an-ai) · [Use it](#use-it) · [Privacy](#privacy) · [Build it yourself](#build-it-yourself) · [Known limits](#known-limits) · [Contributing](#contributing) · [Licence](#licence)

It is free and open source. You bring your own AI: an online service with your own key, or a model that runs on your graphics card.

> This is an early version made by one person with the help of AI. Expect rough edges.

## What it does

- **Talk or type** in English, Hindi or Hinglish. It can answer to its name, or stay silent until you press a key.
- **Plans your day** around deadlines, and reminds you.
- **Researches and explains** with sources, pictures and a guided tour.
- **Works your PC**: opens apps and files, controls media, and presses buttons in other windows when you ask.
- **Reverse engineering**: reads a program or any file without running it. It shows the file type, SHA-256, PE headers, sections, imports and exports, .NET types and methods, and readable text.
- **Create 3D models in Blender**: ask for a model, such as “make a low-poly chair in Blender”. ITACHI writes a Blender Python script, asks for your OK, then runs Blender in the background. You get a `.blend` file and a `.glb` file in `Documents\ITACHI Models`.
- **REA (Reverse Engineer Anything)**: say “rea” and a file path, and ITACHI runs the REA tool on it. REA inspects archives and installers, .NET types and members, Go programs, SQLite databases and JavaScript apps. Deeper native analysis (functions, decompiled code, references) needs Ghidra or IDA and an AI model to use the `rea` tool.
- **Pilot mode**: say “pilot mode” and ITACHI drives the PC step by step. It looks at the window, then clicks, scrolls and types until the job is done. It asks first before anything that sends, posts, pays or deletes. Say “stop” to pause it, or “pilot mode off” to leave.
- **Asks first** before anything that can't be undone, keeps a record of every action, and has an emergency stop.
- **On and off**: say or type “Itachi Off” and ITACHI hides and stays quiet. Say “Itachi On” and it comes back. The same switch is in Settings, under Behaviour.
- **Clean the C: drive**: ITACHI can list your installed apps and open any of them by name. It can also clean old temporary files from the C: drive and empty the Recycle Bin. It never touches documents, photos, downloads or installed programs, and you approve each clean first. Settings, Behaviour has the switch.
- **Your choice of AI**: Gemini, ChatGPT, Claude, OpenRouter, Groq, any server that speaks the OpenAI format, or a model on your own graphics card.
- **Two stronger eye modes**: switch to the Eternal Mangekyo Sharingan or the Rinnegan. Each form has its own eye design and sound.
- **The official desktop look**: the eye sits in the bottom-right corner of your desktop. Answers and notices appear in panels beside it. There is no line at the top of the screen. Press `Ctrl+Alt+H` for the full glass cockpit.
- **Exact sums**: ITACHI uses a calculator tool for money, percentages, time, powers and roots. It does not guess sums in its head.
- **Checks this PC**: it reports the processor, memory in use, graphics card, battery, uptime and free drive space. It only reads.
- **Searches the web without a key**: it uses DuckDuckGo and can then read or open a page.

| Research with its sources | Deep focus, the original eye |
|---|---|
| ![Research window, with demo data](docs/images/research.jpg) | ![Deep focus in gold, with demo data](docs/images/deep-focus.jpg) |

## Eye modes

The eye has three forms. Say or type a name to turn a form on. Add "off" to go back to the first form. A switch takes a few seconds.

| Form | Turn it on with | What it does |
|---|---|---|
| Sharingan | "Sharingan on" | The first form. It is red and it shows when ITACHI thinks deeply. |
| Eternal Mangekyo Sharingan | "Eternal Mangekyo Sharingan on" | A black and crimson eye. It opens five times faster than the first form, and its pattern turns slowly while it is on. For each task it plans first, then works in clear steps. |
| Rinnegan | "Rinnegan on" | A violet eye with rings. It opens nine times faster than the first form. It is the strongest form: it has every skill of the other two forms, works up to 48 steps, checks its own work, and has the Agency Agents skill. |

Turn a form off with "Eternal Mangekyo Sharingan off" or "Rinnegan off". If you choose the original eye in Settings, Behaviour, the first form draws that design instead of the Sharingan. The name and the eye designs belong to their owners; read [NOTICE.md](NOTICE.md).

### The Rinnegan and Agency Agents

[Agency Agents](https://github.com/msitarzewski/agency-agents) is a free, open-source library of expert worker profiles, under the MIT licence. When the Rinnegan is on, ITACHI fetches the library once into `data/agency`. It picks the best expert for the task and works as that expert. For a big task, it can load a team of up to three experts. The first use needs the internet.

## Tools

ITACHI uses these tools by itself when your question needs them.

- **Calculator (`calc`)**: exact arithmetic for money, percentages, time, unit sums, powers and roots. It reads normal sums such as `(1200 + 350) * 0.18` or `sqrt(144) + 2^10`.
- **Web search (`web_search`)**: finds titles, addresses and short snippets through DuckDuckGo, with no key. ITACHI can then read a page with `web_read` or open it in your browser.
- **This PC (`system_info`)**: processor, memory in use, graphics card, battery, uptime and free space on each drive. It only reads.
- **Agency Agents (`agency_agent`)**: only in the Rinnegan. It loads one expert profile for the task, or a team of up to three.

## Install

1. Download `ITACHI-Setup-0.9.0.exe` from the [latest release](https://github.com/techgptoffical/ITACHI/releases/latest) and run it. It needs 64-bit Windows 11, or Windows 10 version 2004 or newer, about 300 MB, and no administrator rights.
2. Windows may say **"Windows protected your PC"**, because the installer isn't signed with a paid certificate. Compare the file's SHA-256 with the one in `SHA256.txt` on the same page, then choose *More info*, *Run anyway*. If they differ, don't run it.

   ```powershell
   Get-FileHash .\ITACHI-Setup-0.9.0.exe
   ```
3. ITACHI opens, and its first page asks for an AI key.

   ![The first page of the settings](docs/images/first-steps.jpg)

To remove it: Windows Settings, Apps, ITACHI. Your data is kept unless you tick the box.

## Give it an AI

You need one of these. All are set under **Settings, AI**; type `settings` to ITACHI to open it.

| Service | Where to get a key | Cost |
|---|---|---|
| Google Gemini | https://aistudio.google.com/apikey | has a free tier; also gives ITACHI its natural voice |
| OpenAI (ChatGPT) | https://platform.openai.com/api-keys | paid by use |
| Anthropic (Claude) | https://platform.claude.com/settings/keys | paid by use |
| OpenRouter | https://openrouter.ai/settings/keys | some models are free |
| Groq | https://console.groq.com/keys | has a free tier |
| Another address | anything that speaks the OpenAI format, such as Ollama or LM Studio | your own |

Paste the key and press Enter. ITACHI checks it, picks a model, and you can choose another one. Keys are encrypted for your Windows account and are sent only to the service they belong to. **Never show a key in a video or a screenshot, and never put one in the source code.**

Without the internet: **Settings, Offline** downloads a voice, speech recognition and an AI model. The tiny AI model also runs on the processor. Speech recognition and the other AI models need an NVIDIA card and the free [Microsoft Visual C++ runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe); that page tells you if yours is missing.

## Use it

| Press | To |
|---|---|
| `Ctrl+Alt+V` | talk; press again to stop |
| `Ctrl+Alt+Space` | type (`Ctrl+Alt+I` if another program uses that) |
| `Ctrl+Alt+H` | open or close the cockpit |
| `Ctrl+Alt+X` | dismiss everything and stop speaking |
| `Ctrl+Alt+Y` / `N` | yes or no when it asks for permission |
| `Ctrl+Alt+End` | emergency stop, until you type `resume` |

Things to try: "what's my plan today", "add a task: edit the video by Friday", "explain black holes visually", "open Notepad", "find my invoice", "remember that I film on Sundays", "pilot mode. Open Calculator and add 12 and 30", "reverse engineer C:\Users\me\Downloads\tool.exe", "rea C:\Users\me\Downloads\setup.exe", "eternal mangekyo sharingan on", "rinnegan on", "what is 18% of 5000", "how much memory is free", "search the web for the price of an RTX 5060". English, Hindi and Hinglish work.

The reverse-engineering commands only read files. They never run them. Give a full path, or the name of a file in your own folders. From an AI chat, ITACHI only analyzes files in your own folders.

The Blender tool needs Blender 4.5 LTS and an AI model that can write Blender Python (`bpy`) scripts. ITACHI runs the script inside Blender only; it never runs the script outside Blender. Each run waits for your approval. A script can take some time to write, and small offline models often make mistakes in it. The `.blend` opens in Blender, and the `.glb` works in many 3D viewers and game engines.

REA is a separate, free, open-source tool from https://github.com/morluto/rea. Install it once with `npm install -g rea-agents`. ITACHI calls it through Node.js. REA saves its full evidence in `data/rea`. A short `rea` command accepts: `rea`, `rea native`, `rea managed`, `rea members`, `rea go`, `rea sqlite`, `rea javascript`, with a file or folder after them. For native functions, decompiled code, references and traces, use an AI chat and the `rea` tool. Those commands need Ghidra or IDA set up for REA. Without one, REA still identifies files and inspects archives, .NET, Go, SQLite and JavaScript targets.

Pilot mode needs an AI model. It works up to 24 steps for one request. ITACHI stops the current press if you touch the mouse or keyboard. Press `Ctrl+Alt+End` to stop everything, then say or type `resume` to work again.

## Privacy

Your memory, tasks and keys stay on your PC, in `%LOCALAPPDATA%\Itachi`. What you ask goes to the AI service you chose. Mail, memory and earlier chats are kept from an online AI unless you allow it. There is no account and no tracking. A web search sends your words to DuckDuckGo. The Rinnegan fetches Agency Agents from GitHub once. The full list is in [docs/SECURITY.md](docs/SECURITY.md).

## Build it yourself

You need Windows 10 or 11, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Git for Windows](https://git-scm.com/download/win). In Git Bash:

```bash
git clone https://github.com/techgptoffical/ITACHI.git
cd ITACHI
bash scripts/get-models.sh small   # three small voice models, about 20 MB
./run.sh                           # builds and starts ITACHI
./test.sh                          # runs the tests
```

A copy built this way keeps its data in its own `data` folder. To remove it, run `.\uninstall.ps1` in PowerShell. It stops ITACHI and removes its shortcuts. Run `.\uninstall.ps1 -All` to also delete the built files, the models and your data. To make the installer, in PowerShell 7:

```powershell
./scripts/package.ps1
```

How it is put together: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). Connecting Google, GitHub or a phone: [docs/INTEGRATIONS.md](docs/INTEGRATIONS.md).

## Known limits

- Developed and tested on one Windows 11 PC. Windows 10 is supported by the code but has not been tested on a real one yet; reports are welcome.
- The offline AI and hearing use an NVIDIA card. Without one, only the tiny offline AI model works, slowly, on the processor. AMD and Intel cards aren't supported for those.
- The small and medium offline models are offered but have had no real testing; the large one has.
- Pressing buttons in other apps works best in ordinary Windows apps and sometimes misses.
- FFmpeg is needed for cutting silence and making subtitles, and isn't included.

## Contributing

Bug reports, ideas and pull requests are welcome. Start with [CONTRIBUTING.md](CONTRIBUTING.md). Report a security problem [privately](.github/SECURITY.md), not in an issue. Changes are listed in [CHANGELOG.md](CHANGELOG.md).

## Licence

The code is under the [MIT licence](LICENSE). Other people's work inside it is listed in [docs/THIRD_PARTY_LICENSES.md](docs/THIRD_PARTY_LICENSES.md). The name and the eye design refer to an existing character and are **not** covered by the MIT licence; read [NOTICE.md](NOTICE.md) before you reuse them. An original eye design, which the MIT licence does cover, can be chosen in Settings under Behaviour.
