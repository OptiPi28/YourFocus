import AppKit
import SwiftUI
import Combine

setbuf(stdout, nil)

// MARK: - Persistenz-Keys

let kSelectedKey = "fk_selected"
let kAutoReopenKey = "fk_auto_reopen"
let kBlockKey = "fk_block"
let kLastMinutesKey = "fk_last_minutes"

let ud = UserDefaults.standard

struct FocusCandidate: Hashable {
    let bundleId: String
    let name: String
}

// MARK: - Farbschema

let accentOrange = Color(red: 1.00, green: 0.62, blue: 0.04)
let accentPink   = Color(red: 1.00, green: 0.22, blue: 0.37)
let accentPurple = Color(red: 0.75, green: 0.35, blue: 0.95)

let accentGradient = LinearGradient(colors: [accentOrange, accentPink, accentPurple],
                                    startPoint: .topLeading, endPoint: .bottomTrailing)
let accentAngular = AngularGradient(gradient: Gradient(colors: [accentOrange, accentPink, accentPurple, accentPink, accentOrange]),
                                    center: .center, angle: .degrees(-135))

// MARK: - Modelle

struct AppItem: Identifiable {
    let id: String        // bundleId
    let name: String
    let path: String
    let icon: NSImage
    var closed: Bool = false
}

final class AppModel: ObservableObject {
    @Published var minutes = 25
    @Published var selected = Set<String>()
    @Published var autoReopen = true
    @Published var blockDuringFocus = true
    @Published var items: [AppItem] = []          // laufende Apps
    @Published var quitSnapshot: [AppItem] = []   // während Fokus: gerade geschlossene Apps
    @Published var focusEnd: Date? = nil
    @Published var remaining = 0
    @Published var total = 0

    var isFocused: Bool { focusEnd != nil }

    init() {
        autoReopen = (ud.object(forKey: kAutoReopenKey) as? Bool) ?? true
        blockDuringFocus = (ud.object(forKey: kBlockKey) as? Bool) ?? true
        let m = ud.integer(forKey: kLastMinutesKey)
        minutes = m > 0 ? m : 25
        if let saved = ud.stringArray(forKey: kSelectedKey) {
            selected = Set(saved)
        }
    }

    func persistSelected() { ud.set(Array(selected), forKey: kSelectedKey) }
    func persistFlags() {
        ud.set(autoReopen, forKey: kAutoReopenKey)
        ud.set(blockDuringFocus, forKey: kBlockKey)
    }
    func persistMinutes() { ud.set(minutes, forKey: kLastMinutesKey) }
}

// MARK: - Circular Dial

func dialArc(center: CGPoint, radius: CGFloat, startDeg: CGFloat, sweepDeg: CGFloat) -> Path {
    var p = Path()
    let steps = max(2, Int(abs(sweepDeg) / 3))
    for i in 0...steps {
        let a = (startDeg + sweepDeg * CGFloat(i) / CGFloat(steps)) * .pi / 180
        let pt = CGPoint(x: center.x + radius * CGFloat(cos(a)),
                         y: center.y + radius * CGFloat(sin(a)))
        if i == 0 { p.move(to: pt) } else { p.addLine(to: pt) }
    }
    return p
}

struct DialView: View {
    @ObservedObject var model: AppModel
    let enabled: Bool
    let onMinutes: (Int) -> Void

    static let maxMinutes = 120
    static let step = 5

    var fraction: Double {
        if model.isFocused, model.total > 0 {
            return max(0, min(1, Double(model.remaining) / Double(model.total)))
        }
        return Double(model.minutes) / Double(Self.maxMinutes)
    }

    var body: some View {
        GeometryReader { geo in
            let size = min(geo.size.width, geo.size.height)
            let r = (size - 30) / 2
            let center = CGPoint(x: geo.size.width / 2, y: geo.size.height / 2)
            let sweep = CGFloat(fraction) * 270.0
            let phi = (135.0 + sweep) * .pi / 180.0
            let kx = center.x + r * CGFloat(cos(phi))
            let ky = center.y + r * CGFloat(sin(phi))

            ZStack {
                // Hintergrundring (270°, start unten links)
                dialArc(center: center, radius: r, startDeg: 135, sweepDeg: 270)
                    .stroke(Color.white.opacity(0.08),
                            style: StrokeStyle(lineWidth: 15, lineCap: .round))

                // Fortschritts-/Auswahlbogen
                dialArc(center: center, radius: r, startDeg: 135, sweepDeg: max(1, sweep))
                    .stroke(enabled ? AnyShapeStyle(accentAngular) : AnyShapeStyle(Color.white.opacity(0.35)),
                            style: StrokeStyle(lineWidth: 15, lineCap: .round))
                    .shadow(color: accentPink.opacity(0.35), radius: 12)

                // Griff am Bogenende
                Circle()
                    .fill(.white)
                    .frame(width: 24, height: 24)
                    .shadow(color: .black.opacity(0.5), radius: 6, y: 2)
                    .overlay(Circle().fill(accentGradient).frame(width: 12, height: 12))
                    .position(x: kx, y: ky)

                // Mitte
                VStack(spacing: 2) {
                    if model.isFocused {
                        Text(String(format: "%d:%02d", model.remaining / 60, model.remaining % 60))
                            .font(.system(size: 52, weight: .bold, design: .rounded))
                            .monospacedDigit()
                            .foregroundStyle(.white)
                        Text("FOCUS ACTIVE")
                            .font(.system(size: 11, weight: .semibold))
                            .tracking(3)
                            .foregroundStyle(accentPink)
                    } else {
                        Text("\(model.minutes)")
                            .font(.system(size: 64, weight: .bold, design: .rounded))
                            .monospacedDigit()
                            .foregroundStyle(.white)
                        Text("MINUTES")
                            .font(.system(size: 12, weight: .semibold))
                            .tracking(4)
                            .foregroundStyle(.white.opacity(0.5))
                    }
                }
            }
            .contentShape(Rectangle())
            .gesture(
                DragGesture(minimumDistance: 0)
                    .onChanged { g in
                        guard enabled else { return }
                        let dx = g.location.x - center.x
                        let dy = g.location.y - center.y
                        if abs(dx) < 3 && abs(dy) < 3 { return }
                        let p = atan2(dy, dx) * 180 / .pi
                        var t = p - 135.0
                        while t < 0 { t += 360 }
                        while t >= 360 { t -= 360 }
                        if t > 270 { t = (t < 315) ? 270 : 0 }
                        var m = Int(((t / 270.0) * Double(Self.maxMinutes) / Double(Self.step)).rounded()) * Self.step
                        m = max(Self.step, min(Self.maxMinutes, m))
                        if m != model.minutes { onMinutes(m) }
                    }
            )
        }
        .frame(height: 250)
    }
}

// MARK: - App-Kachel

struct AppTile: View {
    let item: AppItem
    let selected: Bool
    let dim: Bool
    let onToggle: () -> Void

    var body: some View {
        Button(action: onToggle) {
            VStack(spacing: 6) {
                ZStack(alignment: .topTrailing) {
                    Image(nsImage: item.icon)
                        .resizable()
                        .frame(width: 44, height: 44)
                    if item.closed {
                        Image(systemName: "checkmark.circle.fill")
                            .font(.system(size: 15))
                            .foregroundStyle(.green, Color.black.opacity(0.6))
                            .offset(x: 4, y: -4)
                    }
                }
                Text(item.name)
                    .font(.system(size: 10, weight: .medium))
                    .foregroundStyle(.white.opacity(0.9))
                    .lineLimit(2)
                    .minimumScaleFactor(0.75)
                    .multilineTextAlignment(.center)
                    .frame(maxWidth: 78)
                    .frame(height: 24)
                    .padding(.horizontal, 4)
            }
            .frame(width: 86, height: 86)
            .opacity(dim ? 0.45 : 1)
            .background(
                RoundedRectangle(cornerRadius: 16)
                    .fill(selected
                          ? AnyShapeStyle(accentGradient.opacity(0.16))
                          : AnyShapeStyle(Color.white.opacity(0.06)))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 16)
                    .stroke(selected ? AnyShapeStyle(accentGradient) : AnyShapeStyle(Color.white.opacity(0.08)),
                            lineWidth: selected ? 1.5 : 1)
            )
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Pills / Schalter

struct PresetChip: View {
    let minutes: Int
    let active: Bool
    let onPick: () -> Void
    var body: some View {
        Button(action: onPick) {
            Text("\(minutes)")
                .font(.system(size: 14, weight: .semibold, design: .rounded))
                .foregroundStyle(active ? AnyShapeStyle(Color.black.opacity(0.85)) : AnyShapeStyle(Color.white.opacity(0.7)))
                .frame(width: 46, height: 30)
                .background(Capsule().fill(active ? AnyShapeStyle(accentGradient) : AnyShapeStyle(Color.white.opacity(0.08))))
        }
        .buttonStyle(.plain)
    }
}

struct PillSwitch: View {
    let label: String
    let on: Bool
    let onFlip: () -> Void
    var body: some View {
        Button(action: onFlip) {
            HStack(spacing: 8) {
                ZStack(alignment: on ? .trailing : .leading) {
                    Capsule().fill(on ? AnyShapeStyle(accentGradient) : AnyShapeStyle(Color.white.opacity(0.15)))
                        .frame(width: 36, height: 21)
                    Circle().fill(.white)
                        .frame(width: 15, height: 15)
                        .shadow(color: .black.opacity(0.3), radius: 1)
                        .padding(.horizontal, 3)
                }
                .animation(.spring(response: 0.25, dampingFraction: 0.7), value: on)
                Text(label)
                    .font(.system(size: 11.5, weight: .medium))
                    .foregroundStyle(.white.opacity(0.65))
            }
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Hauptfenster

struct FocusRootView: View {
    @ObservedObject var model: AppModel
    let start: (Int) -> Void
    let stop: () -> Void
    let setMinutes: (Int) -> Void
    let toggleSelection: (AppItem) -> Void
    let flipAutoReopen: () -> Void
    let flipBlock: () -> Void

    static let presets = [15, 25, 45, 50, 90]

    var gridItems: [AppItem] {
        if model.isFocused {
            return model.quitSnapshot
        }
        return model.items
    }

    var body: some View {
        ZStack {
            LinearGradient(colors: [
                Color(red: 0.05, green: 0.06, blue: 0.10),
                Color(red: 0.10, green: 0.05, blue: 0.16)
            ], startPoint: .top, endPoint: .bottom)
            .ignoresSafeArea()

            VStack(spacing: 18) {
                Text("YOUR FOCUS")
                    .font(.system(size: 12, weight: .bold))
                    .tracking(7)
                    .foregroundStyle(.white.opacity(0.4))
                    .padding(.top, 8)

                DialView(model: model, enabled: !model.isFocused) { m in
                    setMinutes(m)
                }
                .padding(.horizontal, 70)

                if !model.isFocused {
                    HStack(spacing: 10) {
                        ForEach(Self.presets, id: \.self) { m in
                            PresetChip(minutes: m, active: model.minutes == m) { setMinutes(m) }
                        }
                    }
                }

                VStack(spacing: 10) {
                    HStack {
                        Text(model.isFocused
                             ? "Closed apps"
                             : "Running apps — select to close")
                            .font(.system(size: 11, weight: .semibold))
                            .foregroundStyle(.white.opacity(0.6))
                        Spacer()
                    }
                    ScrollView(.vertical, showsIndicators: false) {
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 86), spacing: 10)], spacing: 10) {
                            ForEach(gridItems) { item in
                                AppTile(item: item,
                                        selected: model.selected.contains(item.id) || item.closed,
                                        dim: model.isFocused) {
                                    if !model.isFocused { toggleSelection(item) }
                                }
                            }
                        }
                        .padding(.vertical, 2)
                    }
                    .frame(maxHeight: 190)
                }
                .padding(.horizontal, 4)

                HStack(spacing: 0) {
                    Spacer()
                    PillSwitch(label: "Reopen afterwards", on: model.autoReopen, onFlip: {
                        model.autoReopen.toggle(); flipAutoReopen()
                    })
                    Spacer()
                    PillSwitch(label: "Block during focus", on: model.blockDuringFocus, onFlip: {
                        model.blockDuringFocus.toggle(); flipBlock()
                    })
                    Spacer()
                }

                Button(action: model.isFocused ? stop : { start(model.minutes) }) {
                    Label(model.isFocused ? "End focus" : "Start focus",
                          systemImage: model.isFocused ? "stop.fill" : "lock.fill")
                        .font(.system(size: 17, weight: .semibold, design: .rounded))
                        .foregroundStyle(model.isFocused
                                         ? AnyShapeStyle(Color.white.opacity(0.9))
                                         : AnyShapeStyle(Color.black.opacity(0.85)))
                        .frame(maxWidth: .infinity)
                        .frame(height: 52)
                }
                .buttonStyle(.plain)
                .background(
                    RoundedRectangle(cornerRadius: 26)
                        .fill(model.isFocused
                              ? AnyShapeStyle(Color.white.opacity(0.10))
                              : AnyShapeStyle(accentGradient))
                        .shadow(color: model.isFocused ? .clear : accentPink.opacity(0.35), radius: 14, y: 4)
                )
                .padding(.bottom, 4)
            }
            .padding(.horizontal, 26)
        }
        .frame(width: 440, height: 700)
        .preferredColorScheme(.dark)
    }
}

// MARK: - Controller

final class AppController: NSObject, NSApplicationDelegate {

    var statusItem: NSStatusItem!
    var model = AppModel()
    var window: NSWindow?
    var ticker: Timer?
    var quitBundleIds: [String] = []
    var appCache: [FocusCandidate] = []
    var appCacheDate = Date.distantPast

    var testMode = false
    var pendingRefresh: DispatchWorkItem?

    // MARK: Log / Notification

    func log(_ s: String) {
        guard testMode else { return }
        let f = DateFormatter()
        f.dateFormat = "HH:mm:ss"
        print("[\(f.string(from: Date()))] \(s)", terminator: "\n")
    }

    func notify(_ title: String, _ body: String) {
        log("NOTIFY: \(title) — \(body)")
        if !testMode {
            let n = NSUserNotification()
            n.title = title
            n.informativeText = body
            n.soundName = NSUserNotificationDefaultSoundName
            NSUserNotificationCenter.default.deliver(n)
        }
    }

    // MARK: Kandidaten (für Schnellmenü)

    func candidates(force: Bool = false) -> [FocusCandidate] {
        if !force && Date().timeIntervalSince(appCacheDate) < 30 { return appCache }
        var dict: [String: String] = [:]
        for app in NSWorkspace.shared.runningApplications where app.activationPolicy == .regular {
            if let bid = app.bundleIdentifier, let n = app.localizedName { dict[bid] = n }
        }
        let appsDir = "/Applications"
        if let entries = try? FileManager.default.contentsOfDirectory(atPath: appsDir) {
            for e in entries where e.hasSuffix(".app") {
                let path = appsDir + "/" + e
                guard let b = Bundle(path: path), let bid = b.bundleIdentifier else { continue }
                if (b.object(forInfoDictionaryKey: "LSUIElement") as? Bool) == true { continue }
                if (b.object(forInfoDictionaryKey: "LSBackgroundOnly") as? Bool) == true { continue }
                let name = (b.object(forInfoDictionaryKey: "CFBundleDisplayName") as? String)
                    ?? (b.object(forInfoDictionaryKey: "CFBundleName") as? String)
                    ?? String(e.dropLast(4))
                if dict[bid] == nil { dict[bid] = name }
            }
        }
        appCache = dict.map { FocusCandidate(bundleId: $0.key, name: $0.value) }
            .sorted { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedSame }
        appCacheDate = Date()
        return appCache
    }

    // MARK: Laufende Apps für Fenster-Grid

    func refreshItems() {
        var out: [AppItem] = []
        var seen = Set<String>()
        for app in NSWorkspace.shared.runningApplications where app.activationPolicy == .regular {
            guard let bid = app.bundleIdentifier, let url = app.bundleURL, !seen.contains(bid) else { continue }
            seen.insert(bid)
            let name = app.localizedName ?? bid
            out.append(AppItem(id: bid, name: name, path: url.path,
                               icon: NSWorkspace.shared.icon(forFile: url.path)))
        }
        out.sort { $0.name.localizedCaseInsensitiveCompare($1.name) == .orderedSame }
        let newIds = out.map(\.id)
        let oldIds = model.items.map(\.id)
        if newIds != oldIds {
            DispatchQueue.main.async { self.model.items = out }
        }
    }

    // MARK: Launch

    func applicationDidFinishLaunching(_ note: Notification) {
        let boot = CommandLine.arguments.contains("--test") || CommandLine.arguments.contains("--shot")
        if boot { print("DIDFINISH: applicationDidFinishLaunching erreicht") }
        // Echte App: normales Dock-Verhalten; Test-/Screenshot-Läufe bleiben Dock-los
        NSApp.setActivationPolicy(boot ? .accessory : .regular)

        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        statusItem.button?.title = "🎯 Focus"
        statusItem.button?.target = self
        statusItem.button?.action = #selector(statusClicked(_:))
        statusItem.button?.sendAction(on: [.leftMouseUp, .rightMouseUp])

        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(appLaunched(_:)),
            name: NSWorkspace.didLaunchApplicationNotification, object: nil)
        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(appTerminated(_:)),
            name: NSWorkspace.didTerminateApplicationNotification, object: nil)

        // Standard-Auswahl: Teams/Outlook/Zoom falls nichts gespeichert
        if ud.stringArray(forKey: kSelectedKey) == nil {
            model.selected = Set(candidates().filter { c in
                ["teams", "outlook", "zoom"].contains { c.name.lowercased().contains($0) }
            }.map { $0.bundleId })
            model.persistSelected()
        }

        _ = Timer.scheduledTimer(withTimeInterval: 5.0, repeats: true) { [weak self] _ in self?.refreshItems() }
        refreshItems()

        let args = CommandLine.arguments
        if let i = args.firstIndex(of: "--test"), i + 2 < args.count {
            testMode = true
            let appName = args[i + 1]
            let seconds = Int(args[i + 2]) ?? 5
            let blockArg = args.contains("--block")
            model.blockDuringFocus = blockArg
            guard let c = candidates(force: true).first(where: { $0.name.lowercased().contains(appName.lowercased()) }) else {
                print("TEST: App '\(appName)' nicht gefunden"); exit(2)
            }
            model.selected = [c.bundleId]
            model.persistSelected()
            log("TEST-START: app=\(c.name) (\(c.bundleId)) sekunden=\(seconds) block=\(blockArg)")
            startFocus(seconds: seconds)
            // Block-Test: nach 2 s die App erneut starten und schauen ob sie gekickt wird
            if blockArg, let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: c.bundleId) {
                DispatchQueue.main.asyncAfter(deadline: .now() + 2.0) {
                    self.log("TEST: Starte \(c.name) erneut (erwartet: Block)")
                    NSWorkspace.shared.openApplication(at: url, configuration: NSWorkspace.OpenConfiguration()) { _, err in
                        if let e = err { self.log("TEST: Launch-Fehler \(e.localizedDescription)") }
                    }
                }
            }
        } else if args.contains("--shot") {
            testMode = true
            log("SHOT: Fenster wird geöffnet")
            toggleWindow()
            let simulate = args.contains("--simfocus")
            if simulate {
                DispatchQueue.main.asyncAfter(deadline: .now() + 1.0) {
                    self.model.quitSnapshot = Array(self.model.items.prefix(3)).map {
                        var c = $0; c.closed = true; return c
                    }
                    self.model.total = 1500
                    self.model.remaining = 887
                    self.model.focusEnd = Date().addingTimeInterval(887)
                }
            }
            DispatchQueue.main.asyncAfter(deadline: .now() + 2.0) {
                let path = simulate ? "/tmp/fokus_window_focus.png" : "/tmp/fokus_window.png"
                if let cv = self.window?.contentView,
                   let rep = cv.bitmapImageRepForCachingDisplay(in: cv.bounds) {
                    cv.cacheDisplay(in: cv.bounds, to: rep)
                    if let data = rep.representation(using: .png, properties: [:]) {
                        try? data.write(to: URL(fileURLWithPath: path))
                        self.log("SHOT: PNG geschrieben \(path)")
                    }
                }
                exit(0)
            }
        }
        updateTitle()
        if !boot { toggleWindow() }   // Dock-App: Fenster beim Start zeigen
    }

    // Dock-Klick ohne sichtbares Fenster → Fenster öffnen
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if !flag { toggleWindow() }
        return true
    }

    // MARK: Status-Item / Fenster

    @objc func statusClicked(_ sender: Any?) {
        let ev = NSApp.currentEvent
        if ev?.type == .rightMouseUp || ev?.buttonNumber == 1 {
            guard let button = statusItem.button else { return }
            let menu = buildMenu()
            menu.popUp(positioning: nil, at: NSPoint(x: 0, y: button.bounds.height + 4), in: button)
        } else {
            toggleWindow()
        }
    }

    func toggleWindow() {
        if let w = window, w.isVisible {
            w.orderOut(nil)
            return
        }
        if window == nil {
            let root = FocusRootView(
                model: model,
                start: { [weak self] m in self?.startFocus(seconds: m * 60) },
                stop: { [weak self] in self?.endFocus(naturalEnd: false) },
                setMinutes: { [weak self] m in
                    self?.model.minutes = m
                    self?.model.persistMinutes()
                },
                toggleSelection: { [weak self] item in
                    guard let self = self else { return }
                    if self.model.selected.contains(item.id) { self.model.selected.remove(item.id) }
                    else { self.model.selected.insert(item.id) }
                    self.model.persistSelected()
                },
                flipAutoReopen: { self.model.persistFlags() },
                flipBlock: { self.model.persistFlags() }
            )
            let host = NSHostingView(rootView: root)
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 440, height: 700),
                             styleMask: [.titled, .closable, .fullSizeContentView],
                             backing: .buffered, defer: false)
            w.contentView = host
            w.title = "Your Focus"
            w.titlebarAppearsTransparent = true
            w.titleVisibility = .hidden
            w.isMovableByWindowBackground = true
            w.isReleasedWhenClosed = false
            w.backgroundColor = NSColor(calibratedRed: 0.05, green: 0.06, blue: 0.10, alpha: 1)
            w.standardWindowButton(.zoomButton)?.isHidden = true
            w.standardWindowButton(.miniaturizeButton)?.isHidden = true
            w.center()
            window = w
        }
        window?.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    // MARK: Titel / Ticker

    func updateTitle() {
        if let end = model.focusEnd {
            let d = max(0, Int(end.timeIntervalSinceNow))
            statusItem.button?.title = String(format: "🔒 %d:%02d", d / 60, d % 60)
        } else {
            statusItem.button?.title = "🎯 Focus"
        }
    }

    func tick() {
        guard let end = model.focusEnd else { return }
        if Date() >= end {
            endFocus(naturalEnd: true)
            return
        }
        model.remaining = max(0, Int(end.timeIntervalSinceNow))
        // Watchdog: blockierte Apps die noch/wieder laufen, schliessen
        if model.blockDuringFocus {
            for bid in model.selected {
                if let app = runningApp(bundleId: bid), !app.isTerminated {
                    log("Watchdog: \(app.localizedName ?? bid) ist aktiv → wird geschlossen")
                    app.forceTerminate()
                }
            }
        }
        updateTitle()
    }

    func runningApp(bundleId: String) -> NSRunningApplication? {
        NSWorkspace.shared.runningApplications.first {
            $0.bundleIdentifier == bundleId && $0.activationPolicy == .regular
        }
    }

    // MARK: Fokus starten / beenden

    @objc func startFromMenu(_ sender: NSMenuItem) {
        model.minutes = sender.tag
        model.persistMinutes()
        startFocus(seconds: sender.tag * 60)
    }

    func snapshotForQuit() {
        var snaps: [AppItem] = []
        for bid in quitBundleIds {
            guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid) else { continue }
            let b = Bundle(path: url.path)
            let name = (b?.object(forInfoDictionaryKey: "CFBundleDisplayName") as? String)
                ?? (b?.object(forInfoDictionaryKey: "CFBundleName") as? String)
                ?? bid
            snaps.append(AppItem(id: bid, name: name, path: url.path,
                                 icon: NSWorkspace.shared.icon(forFile: url.path), closed: true))
        }
        model.quitSnapshot = snaps
    }

    func startFocus(seconds: Int) {
        guard model.focusEnd == nil else { return }
        quitBundleIds = []
        let sel = model.selected
        let cs = candidates(force: true)
        for c in cs where sel.contains(c.bundleId) {
            if let app = runningApp(bundleId: c.bundleId) {
                quitBundleIds.append(c.bundleId)
                log("Schliesse \(c.name)")
                app.terminate()
                let pid = app.processIdentifier
                DispatchQueue.main.asyncAfter(deadline: .now() + 2.5) {
                    if let a = NSRunningApplication(processIdentifier: pid), !a.isTerminated {
                        a.forceTerminate()
                    }
                }
            }
        }
        snapshotForQuit()
        model.total = seconds
        model.remaining = seconds
        model.focusEnd = Date().addingTimeInterval(TimeInterval(seconds))
        ticker?.invalidate()
        ticker = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in self?.tick() }
        updateTitle()
        let m = seconds / 60
        notify("🎯 Focus started", m > 0 ? "\(m) minutes – apps closed." : "Apps closed.")
    }

    func endFocus(naturalEnd: Bool) {
        guard model.focusEnd != nil else { return }
        model.focusEnd = nil
        model.quitSnapshot = []
        ticker?.invalidate()
        ticker = nil
        let reopen = quitBundleIds
        quitBundleIds = []
        updateTitle()
        if model.autoReopen {
            for (i, bid) in reopen.enumerated() {
                DispatchQueue.main.asyncAfter(deadline: .now() + 1.0 + Double(i) * 0.8) {
                    if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bid) {
                        self.log("Öffne \(bid) wieder")
                        NSWorkspace.shared.openApplication(at: url, configuration: NSWorkspace.OpenConfiguration()) { app, err in
                            if let e = err { self.log("Wiederöffnen fehlgeschlagen \(bid): \(e.localizedDescription)") }
                        }
                    }
                }
            }
        }
        notify(naturalEnd ? "✅ Focus ended" : "Focus ended",
               model.autoReopen ? "Apps are reopening." : "Keep going!")
        if testMode && !CommandLine.arguments.contains("--shot") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 5.0) { exit(0) }
        }
    }

    @objc func stopFocus() { endFocus(naturalEnd: false) }

    // MARK: Blockade / Refresh-Anlässe

    @objc func appLaunched(_ note: Notification) {
        scheduleRefresh()
        guard model.focusEnd != nil, model.blockDuringFocus,
              let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication,
              let bid = app.bundleIdentifier,
              model.selected.contains(bid),
              app.activationPolicy == .regular
        else { return }
        log("BLOCK: \(app.localizedName ?? bid) während Fokus gestartet → wird geschlossen")
        notify("🚫 Your Focus", "\(app.localizedName ?? bid) is blocked.")
        app.forceTerminate()
    }

    @objc func appTerminated(_ note: Notification) {
        scheduleRefresh()
    }

    func scheduleRefresh() {
        pendingRefresh?.cancel()
        let w = DispatchWorkItem { [weak self] in self?.refreshItems() }
        pendingRefresh = w
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.5, execute: w)
    }

    // MARK: Schnellmenü (Rechtsklick)

    func buildMenu() -> NSMenu {
        let menu = NSMenu()
        if model.isFocused {
            let d = max(0, Int((model.focusEnd ?? Date()).timeIntervalSinceNow))
            menu.addItem(NSMenuItem(title: String(format: "🔒 Focus active – %d:%02d left", d / 60, d % 60),
                                    action: nil, keyEquivalent: ""))
            let stop = NSMenuItem(title: "End focus now", action: #selector(stopFocus), keyEquivalent: "")
            stop.target = self
            menu.addItem(stop)
        } else {
            let dur = NSMenuItem(title: "⏱ Start focus", action: nil, keyEquivalent: "")
            let sub = NSMenu()
            for m in [15, 25, 45, 50, 90] {
                let it = NSMenuItem(title: "\(m) minutes", action: #selector(startFromMenu(_:)), keyEquivalent: "")
                it.target = self
                it.tag = m
                sub.addItem(it)
            }
            sub.addItem(.separator())
            let custom = NSMenuItem(title: "Custom time…", action: #selector(customDuration), keyEquivalent: "")
            custom.target = self
            sub.addItem(custom)
            dur.submenu = sub
            menu.addItem(dur)
        }

        let winItem = NSMenuItem(title: "🪟 Open window", action: #selector(openWindowFromMenu), keyEquivalent: "")
        winItem.target = self
        menu.addItem(winItem)

        menu.addItem(.separator())
        menu.addItem(NSMenuItem(title: "Quit Your Focus", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q"))
        return menu
    }

    @objc func openWindowFromMenu() { toggleWindow() }

    @objc func customDuration() {
        let alert = NSAlert()
        alert.messageText = "Custom focus time"
        alert.informativeText = "Minutes:"
        alert.addButton(withTitle: "Start")
        alert.addButton(withTitle: "Cancel")
        let tf = NSTextField(frame: NSRect(x: 0, y: 0, width: 120, height: 24))
        tf.stringValue = String(model.minutes)
        alert.accessoryView = tf
        NSApp.activate(ignoringOtherApps: true)
        if alert.runModal() == .alertFirstButtonReturn, let m = Int(tf.stringValue), m > 0 {
            model.minutes = m
            model.persistMinutes()
            startFocus(seconds: m * 60)
        }
    }
}

let app = NSApplication.shared
let controller = AppController()
app.delegate = controller
app.run()
