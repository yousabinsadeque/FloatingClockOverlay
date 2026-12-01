import AppKit
import CoreGraphics

enum ScreenSampler {
    /// Brightness behind one clock window. `cardRect` is the card's frame in that
    /// window's SwiftUI coordinates (top-left origin). Each mirror samples its own window.
    static func averageBrightness(under window: NSWindow, cardRect: CGRect?) -> CGFloat {
        let clockWindowNumber = CGWindowID(window.windowNumber)
        let frame = window.frame
        var x = frame.origin.x
        var y = frame.origin.y
        var w = frame.width
        var h = frame.height

        // Sample only under the card (matters in full-screen mode, where the
        // window spans the whole display but the card is a small clock).
        if let card = cardRect, card.width > 0, card.height > 0,
           card.width <= frame.width + 1, card.height <= frame.height + 1 {
            x = frame.minX + card.minX
            y = frame.maxY - card.maxY
            w = card.width
            h = card.height
        }

        guard w > 0, h > 0 else { return -1 }

        // Cocoa's origin is the bottom-left of the primary display; CoreGraphics'
        // is the top-left of it. Flip against the primary display's height, not
        // the tallest screen's top edge, or multi-monitor setups sample the wrong spot.
        let mainH = NSScreen.screens.first?.frame.height ?? 0
        let cgRect = CGRect(x: x, y: mainH - y - h, width: w, height: h)

        // Method 1: Screen capture (requires Screen Recording permission)
        if hasCapturePermission {
            let listOption: CGWindowListOption = clockWindowNumber > 0
                ? .optionOnScreenBelowWindow
                : .optionOnScreenOnly
            let windowID = clockWindowNumber > 0 ? clockWindowNumber : CGWindowID(0)

            if let image = CGWindowListCreateImage(
                cgRect, listOption, windowID,
                [.boundsIgnoreFraming, .nominalResolution]
            ) {
                return brightnessOfImage(image)
            }
        }

        // Method 2: Check window list below the clock for dark/light appearance
        let centerCG = CGPoint(x: x + w / 2, y: mainH - y - h / 2)
        if let windowBrightness = brightnessFromWindowList(at: centerCG, below: clockWindowNumber) {
            return windowBrightness
        }

        // Method 3: Sample the desktop wallpaper directly (no permission needed)
        return wallpaperBrightness(x: x, y: y, w: w, h: h)
    }

    // Without this grant only the approximate fallbacks below are available.
    // Ad-hoc signed builds get a new signature on every rebuild, which silently
    // invalidates a previously granted permission.
    static var hasCapturePermission: Bool { CGPreflightScreenCaptureAccess() }

    /// Explains the permission in the app's own words, then shows the macOS prompt.
    /// macOS labels it "Screen & System Audio Recording", which sounds like more than
    /// the app uses, so the note says exactly what is read. On launch the note shows
    /// at most once per build, so restarts don't nag; turning Adaptive Color on always shows it.
    static func requestPermissionIfNeeded(fromLaunch: Bool = false) {
        if hasCapturePermission { rememberGranted(); return }
        let defaults = UserDefaults.standard
        let build = Bundle.main.infoDictionary?["CFBundleVersion"] as? String ?? ""
        if fromLaunch && defaults.string(forKey: "screenPermissionNoteBuild") == build { return }
        defaults.set(build, forKey: "screenPermissionNoteBuild")
        // Run after the current toggle/launch work finishes, not inside a SwiftUI update.
        DispatchQueue.main.async {
            // Both Adaptive toggles can fire for one change; show a single note.
            guard !hasCapturePermission, !noteShowing else { return }
            noteShowing = true
            defer { noteShowing = false }
            if showPermissionNote() { CGRequestScreenCaptureAccess() }
        }
    }
    private static var noteShowing = false

    /// Returns true when the user chooses Continue.
    private static func showPermissionNote() -> Bool {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = NSLocalizedString("Adaptive Color needs Screen Recording", comment: "")
        alert.informativeText = NSLocalizedString("Floating Clock Overlay only looks at the small area of the screen behind the clock, to pick a text color you can read. It never records audio, and nothing is saved or sent anywhere.\n\nmacOS may call this permission “Screen & System Audio Recording”.", comment: "")
        alert.addButton(withTitle: NSLocalizedString("Continue", comment: ""))
        alert.addButton(withTitle: NSLocalizedString("Not Now", comment: ""))
        return alert.runModal() == .alertFirstButtonReturn
    }

    /// Set once Screen Recording has worked. If it's off again later, an update most
    /// likely left a stale entry in the permission list (see ScreenRecordingWarning).
    static var wasGrantedBefore: Bool { UserDefaults.standard.bool(forKey: "screenCaptureWasGranted") }
    static func rememberGranted() { UserDefaults.standard.set(true, forKey: "screenCaptureWasGranted") }

    // A new Screen Recording grant only takes effect after the app restarts.
    static func relaunch() {
        let script = "while kill -0 \(ProcessInfo.processInfo.processIdentifier) 2>/dev/null; do sleep 0.2; done; /usr/bin/open \"$1\""
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/sh")
        p.arguments = ["-c", script, "sh", Bundle.main.bundleURL.path]
        try? p.run()
        NotificationCenter.default.post(name: .quitApp, object: nil)
    }

    static func openScreenRecordingSettings() {
        if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture") {
            NSWorkspace.shared.open(url)
        }
    }

    /// Perceived brightness (0–1) of a SwiftUI/AppKit color, or nil if it can't be resolved.
    static func luminance(of color: NSColor) -> CGFloat? {
        guard let c = color.usingColorSpace(.sRGB) else { return nil }
        return 0.2126 * c.redComponent + 0.7152 * c.greenComponent + 0.0722 * c.blueComponent
    }

    // Use CGWindowListCopyWindowInfo to find windows below the clock and check
    // if they're likely light or dark based on their owner app's appearance
    private static func brightnessFromWindowList(at point: CGPoint, below clockWindowNumber: CGWindowID) -> CGFloat? {
        guard let windowList = CGWindowListCopyWindowInfo(
            [.optionOnScreenOnly, .excludeDesktopElements],
            kCGNullWindowID
        ) as? [[String: Any]] else { return nil }

        var foundOurWindow = false

        for info in windowList {
            let windowNum = info[kCGWindowNumber as String] as? Int ?? 0
            let layer = info[kCGWindowLayer as String] as? Int ?? 0

            if CGWindowID(windowNum) == clockWindowNumber {
                foundOurWindow = true
                continue
            }

            if !foundOurWindow { continue }
            if layer > 20 { continue }

            if let boundsDict = info[kCGWindowBounds as String] as? [String: Any],
               let wx = boundsDict["X"] as? CGFloat,
               let wy = boundsDict["Y"] as? CGFloat,
               let ww = boundsDict["Width"] as? CGFloat,
               let wh = boundsDict["Height"] as? CGFloat {
                let windowRect = CGRect(x: wx, y: wy, width: ww, height: wh)
                if windowRect.contains(point) {
                    // Try capturing this specific window's image
                    if let img = CGWindowListCreateImage(
                        .null, .optionIncludingWindow, CGWindowID(windowNum),
                        [.boundsIgnoreFraming, .nominalResolution]) {
                        return brightnessOfImage(img)
                    }
                    // No capture permission — use system appearance as heuristic
                    let isDark = NSApp.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
                    return isDark ? 0.15 : 0.85
                }
            }
        }

        return nil
    }

    private static func wallpaperBrightness(x: CGFloat, y: CGFloat, w: CGFloat, h: CGFloat) -> CGFloat {
        let clockCenter = NSPoint(x: x + w / 2, y: y + h / 2)
        guard let screen = NSScreen.screens.first(where: { $0.frame.contains(clockCenter) }) ?? NSScreen.main else { return -1 }
        guard let wallpaperURL = NSWorkspace.shared.desktopImageURL(for: screen) else { return -1 }
        guard let image = NSImage(contentsOf: wallpaperURL) else { return -1 }
        guard let cgImage = image.cgImage(forProposedRect: nil, context: nil, hints: nil) else { return -1 }

        let sf = screen.frame
        let relX = (clockCenter.x - sf.origin.x) / sf.width
        let relY = (clockCenter.y - sf.origin.y) / sf.height

        let imgW = CGFloat(cgImage.width)
        let imgH = CGFloat(cgImage.height)

        // Map screen position → image pixel. Most wallpapers are "fill screen"
        // (scaled proportionally, overflow cropped), so a plain relX * imgW is
        // off whenever the image and screen aspect ratios differ.
        let options = NSWorkspace.shared.desktopImageOptions(for: screen)
        let stretched = (options?[.imageScaling] as? UInt).flatMap(NSImageScaling.init(rawValue:)) == .scaleAxesIndependently
        var sampleX = relX * imgW
        var sampleY = (1.0 - relY) * imgH
        if !stretched {
            let scale = max(sf.width / imgW, sf.height / imgH)
            let shownW = imgW * scale, shownH = imgH * scale
            let offsetX = (shownW - sf.width) / 2
            let offsetY = (shownH - sf.height) / 2
            sampleX = (relX * sf.width + offsetX) / scale
            sampleY = ((1.0 - relY) * sf.height + offsetY) / scale
        }

        let sampleSize = 40
        let cropRect = CGRect(
            x: max(0, sampleX - CGFloat(sampleSize / 2)),
            y: max(0, sampleY - CGFloat(sampleSize / 2)),
            width: CGFloat(sampleSize),
            height: CGFloat(sampleSize)
        )

        guard let cropped = cgImage.cropping(to: cropRect) else { return -1 }
        return brightnessOfImage(cropped)
    }

    private static func brightnessOfImage(_ image: CGImage) -> CGFloat {
        let sampleSize = 8
        guard let ctx = CGContext(
            data: nil,
            width: sampleSize, height: sampleSize,
            bitsPerComponent: 8, bytesPerRow: sampleSize * 4,
            space: CGColorSpaceCreateDeviceRGB(),
            bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
        ) else { return -1 }

        ctx.draw(image, in: CGRect(x: 0, y: 0, width: sampleSize, height: sampleSize))

        guard let data = ctx.data else { return -1 }
        let ptr = data.bindMemory(to: UInt8.self, capacity: sampleSize * sampleSize * 4)

        var totalBrightness: Double = 0
        let pixelCount = sampleSize * sampleSize
        for i in 0..<pixelCount {
            let offset = i * 4
            let r = Double(ptr[offset])     / 255.0
            let g = Double(ptr[offset + 1]) / 255.0
            let b = Double(ptr[offset + 2]) / 255.0
            totalBrightness += 0.2126 * r + 0.7152 * g + 0.0722 * b
        }

        return CGFloat(totalBrightness / Double(pixelCount))
    }
}
