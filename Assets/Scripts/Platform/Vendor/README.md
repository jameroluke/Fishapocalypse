Official Poki Unity SDK for Unity 2022 / Unity 6, downloaded 2026-09-13.

Source: https://game-cdn.poki.com/wrappers/v3/unity2022.zip
Archive SHA-256: 6F3CB8D96790BD3BE0A4F7B5E74CE5C5A8518C9F0BD947CBC47DCCC9FD16AA77
Guide: https://developers.poki.com/guide/sdk-unity

PokiUnitySDK.cs and Assets/Plugins/PokiSDKBridge.jslib are unmodified vendor files.
The wrapper is under Scripts so Fishapocalypse.Runtime can reference it.
Only FishingPokiService calls the wrapper, guarded by UNITY_WEBGL && !UNITY_EDITOR.

Assets/WebGLTemplates/poki-template comes from the same archive. Its HTML fixes
the game viewport at 9:16, removes the demo notice, and disables demo screenshots.
The supplied loader thumbnail remains a placeholder until Poki sets the game's artwork.
