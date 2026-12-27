# LiveCaster

Cast yourself with a watermark. LiveCaster is a small ASP.NET Core app for streaming your camera and microphone from one browser to viewers in others, using WebRTC.

## Features

- **Presenter Studio:** broadcast audio, video or both, with a local preview and a count of audience peers.
- **Watermark:** a text watermark (up to 45 characters) placed in any of the four corners.
- **Live captions:** a caption (up to 140 characters) shown over the stream.
- **Shareable sessions:** each session has a 6-character ID and a link. Viewers can enter either one.
- **Automatic updates:** viewers see when the session starts or ends.
- **Localization endpoints:** UI strings are available as JSON, with fuzzy search.

The watermark and caption are overlays drawn by the viewer's page. They are not encoded into the video.

## Tech stack

- .NET 10, ASP.NET Core MVC
- SignalR for signaling and session state
- WebRTC for media, with Google's public STUN server
- Plain JavaScript and CSS on the client

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a browser with WebRTC support. Presenting also needs a camera or microphone.

```bash
git clone https://github.com/nickleus-j/LiveCaster.git
cd LiveCaster
dotnet dev-certs https --trust
dotnet run --project LiveCaster --launch-profile https
```

Then open https://localhost:7021.

Browsers only allow camera and microphone access over HTTPS or on `localhost`. To reach viewers on other devices, host the app at an HTTPS address they can open. A `localhost` link works only on your own machine.

## Usage

**Present**

1. On the home page, create a session.
2. Enter a stage name and choose audio, video or both.
3. Go live and allow access to your devices.
4. Copy the audience link and share it.
5. Optionally add a caption or watermark. Changes reach viewers within about 2 seconds.
6. End the broadcast when you're done.

**Watch**

Open the shared link, or paste the link or session ID into the join box on the home page.

## Routes

| Route | Description |
| --- | --- |
| `/` | Home: create or join a session |
| `/Presenter` | Presenter Studio |
| `/Watch?code={code}` | Audience view |
| `/Localization?culture=en-US` | All UI strings as JSON |
| `/Localize/{key}` | One string by key |
| `/FindLocale/{term}` | Fuzzy search of keys and values |
| `/hubs/stream` | SignalR hub |

The localization endpoints are public, so don't put sensitive text in the resource file.

## Project structure

```
LiveCaster/
├── Controllers/   Pages and localization endpoints
├── Hubs/          SignalR signaling (StreamHub)
├── Models/        Session state
├── Services/      Session registry and localization search
├── Views/         Razor pages
├── wwwroot/       Styles, scripts (js/streamstage.js) and libraries
└── Resources.resx UI strings
```

## Limitations

- Sessions are held in memory. They are lost on restart and aren't shared between server instances.
- The presenter opens a separate connection to each viewer, so upload bandwidth limits audience size.
- No TURN server is configured, so some restrictive networks won't connect.
- There is no authentication. Anyone who has a session ID can watch, and the hub doesn't verify who is presenting. Add access control before using it publicly.

## License

Released under the MIT License. See [LICENSE](LICENSE).
