# ScanDrop

[Türkçe](README.md) | **English**

A small Windows app that moves files, photos and text between your phone and your computer over Wi-Fi. **Nothing to install on the phone:** scan the QR code on the screen and use the page that opens. For iPhone and Android.

**[Download ScanDrop.exe](https://github.com/uslumehmet/ScanDrop/releases/latest/download/ScanDrop.exe)** · Windows 10 / 11 · No installation needed

![The window on the computer and the page on the phone](docs/screenshot.png)

## What it does

- Sends photos, videos, documents and text from the phone to the computer
- Sends files, folders and text from the computer to the phone; paste screenshots with Ctrl+V
- Saves received files one by one or all together with **Download all**
- On iPhone, saves photos and videos straight to the gallery and documents to Files
- **Clear list** empties the list without deleting any files
- Turkish and English interface

## How to use

1. Download the exe and double-click it. If Windows asks about network access, choose **Allow**.
2. Scan the QR code with your phone's camera. Both devices must be on the same network; if there is no Wi-Fi, you can share your phone's internet with the computer.
3. To send from the phone, use the buttons on the page. Received files are listed in the window, and **Download** saves them to your Downloads folder. Pick another folder with **Change save location**.
4. To send from the computer, drop a file or folder on the window. It shows up on the phone page.

If the phone can't connect, click **Phone can't connect?** in the window.

Windows may show a "Windows protected your PC" warning the first time. It appears because the app is not signed; choose **More info → Run anyway** to continue.

## Why does a GitHub page open on iPhone?

iPhone only lets a web page open the save menu on secure (https) addresses. Your computer's local address is not https, so **Save to gallery** and **Save to Files** briefly open [uslumehmet.github.io/ScanDrop](https://uslumehmet.github.io/ScanDrop/).

Files are passed to that page inside the phone and are never uploaded. Its code is in the [yardimci-sayfa](yardimci-sayfa/index.html) folder. Without internet on the phone, pictures can be saved one by one and documents with **Download**.

## Security

- Files never go to the internet, they move directly between the two devices
- The QR code contains a secret that changes every time the app starts, and nobody can open the page without it. **New QR code** signs connected phones out
- Existing files are never overwritten and interrupted files are deleted
- Files you haven't downloaded are kept when you close the app and listed again next time
- Transfers on the local network are not encrypted (HTTP). Don't send private things such as IDs or passwords on a Wi-Fi you share with strangers

## Development

Written in C# and .NET 10 (WPF and Kestrel). You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build it, but not to use the app.

```
dotnet run --project src/ScanDrop -- --yerel
dotnet test
dotnet publish src/ScanDrop -p:PublishProfile=tek-dosya -o publish
```

`--yerel` is for trying the app on this computer only, without opening it to the network.

- `src/ScanDrop`: the window
- `src/ScanDrop.Core`: the server, the rules and the phone page (`Web`)
- `yardimci-sayfa`: the page that opens the save menu on iPhone. It is published from the `gh-pages` branch and its address is in `AppInfo.HelperPage`
- `tests`: unit tests

QR codes are drawn with [QRCoder](https://github.com/codebude/QRCoder).

## License

[MIT](LICENSE)
