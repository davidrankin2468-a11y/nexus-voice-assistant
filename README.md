# Nexus Voice Assistant

Windows 11 desktop assistant with a background microphone listener, tray controls, and a desktop status indicator. Independent from the previous assistant.

## Prototype

Say “Hey Nexus,” wait for the spoken prompt, then ask for the time, date, or outdoor temperature. For weather, say your US ZIP code when prompted. It stays on the PC and is used with Open-Meteo to retrieve the local temperature. Follow-up commands stay open for 12 seconds after each reply. Say “go to sleep” to end the session. The tray menu lets you pause microphone recognition, hide the indicator, or exit. The current speech implementation uses the Windows en-US recognizer and installed Windows speech voice. Reminders, Gmail, and natural conversation are pending.

## Build and release

GitHub Actions builds the Windows executable and a single per-user Inno Setup installer. A development installer is available from a successful workflow's artifacts and requires no signing secret. Development installers have updating disabled. The release workflow requires the repository secret `RELEASE_SIGNING_KEY` containing the persistent RSA private key in .NET XML form. Keep the same key for future releases. The installer embeds the corresponding public key. This signing setup authenticates the update feed and installer payload and is separate from Windows Authenticode.

To publish, increment the three-part version in `assistant/Nexus.csproj`, then run the Windows installer workflow on main with Publish enabled. The update manifest and installer will appear together on GitHub Releases. The Vercel project uses the `web` directory and the production alias `nexus-voice-assistant.vercel.app`. Its download and versioned update URLs redirect to GitHub release assets. This design requires publicly accessible release assets.

The app checks for updates while idle. It verifies the signature, rejects older versions, verifies the installer hash, then starts the installer silently and closes. Setup launches the new version. The installer adds a per-user sign-in shortcut.
