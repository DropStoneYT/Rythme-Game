# Copilot instructions

## Project context

- This is a Unity 6.6 rhythm game written in C#.
- The project uses the Unity Input System, UGUI, and URP. Prefer these existing packages and APIs; do not add dependencies or introduce another framework without a clear need.
- Follow the project’s existing scene, prefab, asset, and code patterns. Do not assume game mechanics or create placeholder behavior when requirements are not specified.

## Architecture

- Always structure each feature around specialized, single-purpose classes and services. Keep presentation, input handling, gameplay rules, timing, audio, and persistence in their appropriate components or services instead of accumulating unrelated responsibilities in one `MonoBehaviour`.
- Keep Unity-facing components thin: use them to connect scene objects and lifecycle events to focused feature logic. Put reusable or testable game rules in focused C# classes; use services for feature operations that should not belong to a scene object.
- Keep service ownership and lifetime explicit. Do not add global singletons, service locators, or broad “manager” classes as shortcuts.
- Use `ScriptableObject` assets for shared designer-authored configuration when appropriate; do not use them as a default substitute for runtime state or services.
- Keep changes scoped to the requested feature. Reuse existing code and assets where practical, and avoid speculative abstractions.

## Unity and C# conventions

- Match the existing style: PascalCase for types and methods, camelCase for private fields and parameters, and `[SerializeField] private` for Inspector-assigned references.
- Always add concise comments to important lines of code and complicated algorithms. Explain non-obvious intent, assumptions, or invariants rather than restating what the code already says.
- Keep each `MonoBehaviour` in a correspondingly named `.cs` file. Use `sealed` for leaf components when consistent with the feature.
- Prefer serialized references and explicit setup over repeated scene-wide searches or hidden object creation. Validate required Inspector references and report actionable errors with Unity context; do not silently continue in a broken state.
- Respect Unity lifecycle ordering. Subscribe to events when enabled and unsubscribe when disabled or destroyed; avoid duplicate subscriptions and stale references.
- Use the Input System for input and preserve existing input-action configuration. Do not introduce legacy input APIs.
- Prefer existing prefabs, scenes, and UI assets over building duplicate runtime UI. Preserve serialized scene and prefab behavior when editing them.
- Use Unity-supported C# and APIs available to the project’s editor version. Avoid unnecessary allocations in frequently called gameplay paths.

## Rhythm-game behavior

- Treat musical timing as a core gameplay concern. For beat-accurate playback and scheduling, use Unity’s audio DSP clock (`AudioSettings.dspTime`) rather than frame time, `Time.time`, or coroutine wake-up time as the source of truth.
- Keep beat/timing calculations separate from presentation and frame updates. Drive visual feedback from the timing model without making frame rate determine hit results.
- Keep timing windows, calibration offsets, and chart or song data explicit and configurable where the feature requires them. Do not invent values or scoring rules that were not requested.
- Capture or evaluate player input against an appropriate timestamp and the timing model when implementing rhythm judgments; avoid judging accuracy solely by when a frame happens to run.

## Quality and changes

- Make the smallest complete change that satisfies the request, and update directly related assets or documentation when needed.
- Handle invalid configuration and runtime failures explicitly. Do not hide errors with broad catches, silent defaults, or success-shaped fallbacks.
- Add or update focused tests for logic that can be tested independently of Unity scene execution. Validate the relevant Unity compilation or tests when available.
- Do not hand-edit generated project files or fabricate Unity `.meta` GUIDs. Preserve existing metadata and let Unity generate metadata for new assets when appropriate.
