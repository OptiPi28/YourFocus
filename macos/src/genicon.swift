import AppKit

// Icon-Generator: zeichnet den FokusZeit-Dial als App-Icon in alle benötigten Größen.

let outDir = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "/tmp/AppIcon.iconset"

let stops: [(CGFloat, (r: CGFloat, g: CGFloat, b: CGFloat))] = [
    (0.00, (1.00, 0.62, 0.04)),
    (0.33, (1.00, 0.22, 0.37)),
    (0.66, (0.75, 0.35, 0.95)),
    (1.00, (1.00, 0.22, 0.37)),
]

func colorAt(_ t: CGFloat) -> NSColor {
    let t = max(0, min(1, t))
    for i in 0..<(stops.count - 1) {
        let (a, ca) = stops[i], (b, cb) = stops[i + 1]
        if t <= b {
            let f = (t - a) / (b - a)
            return NSColor(calibratedRed: ca.r + (cb.r - ca.r) * f,
                           green: ca.g + (cb.g - ca.g) * f,
                           blue: ca.b + (cb.b - ca.b) * f, alpha: 1)
        }
    }
    return NSColor(calibratedRed: 1, green: 0.22, blue: 0.37, alpha: 1)
}

func drawIcon(size S: CGFloat, to rep: NSBitmapImageRep) {
    guard let ctx = NSGraphicsContext(bitmapImageRep: rep) else { return }
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = ctx
    let s = S / 1024.0
    let rect = NSRect(x: 0, y: 0, width: S, height: S)

    // Hintergrund-Squircle mit dunklem Verlauf
    let bg = NSBezierPath(roundedRect: rect.insetBy(dx: S * 0.02, dy: S * 0.02),
                          xRadius: S * 0.185, yRadius: S * 0.185)
    if let grad = NSGradient(starting: NSColor(calibratedRed: 0.06, green: 0.07, blue: 0.11, alpha: 1),
                             ending: NSColor(calibratedRed: 0.17, green: 0.06, blue: 0.21, alpha: 1)) {
        grad.draw(in: bg, angle: -65)
    }

    // Koordinaten: y zeigt nach oben (Bitmap-Repräsentation).
    // Unten links = 225°, im Uhrzeigersinn = Winkel abnehmend, 270°-Gauge endet bei -45°.
    let cx = S / 2, cy = S / 2
    let r: CGFloat = 340 * s
    let lineW: CGFloat = 78 * s

    // Track
    let track = NSBezierPath()
    track.appendArc(withCenter: NSPoint(x: cx, y: cy), radius: r,
                    startAngle: 225, endAngle: -45, clockwise: true)
    track.lineWidth = lineW
    track.lineCapStyle = .round
    NSColor(calibratedWhite: 1, alpha: 0.14).setStroke()
    track.stroke()

    // Farbverlaufsbogen in Segmenten
    let segs = 90
    for i in 0..<segs {
        let t0 = CGFloat(i) / CGFloat(segs)
        let t1 = CGFloat(i + 1) / CGFloat(segs)
        let a0 = 225 - 270 * t0
        let a1 = 225 - 270 * t1 - 2.2   // Überlappung für sauberen Übergang
        let p = NSBezierPath()
        p.move(to: NSPoint(x: cx + r * cos(a0 * .pi / 180), y: cy + r * sin(a0 * .pi / 180)))
        p.line(to: NSPoint(x: cx + r * cos(a1 * .pi / 180), y: cy + r * sin(a1 * .pi / 180)))
        p.lineWidth = lineW
        p.lineCapStyle = .round
        colorAt((t0 + t1) / 2).setStroke()
        p.stroke()
    }

    // Griff am Bogenende (unten rechts, -45°)
    let kx = cx + r * cos(-45 * .pi / 180)
    let ky = cy + r * sin(-45 * .pi / 180)
    let knobOuter = NSBezierPath(ovalIn: NSRect(x: kx - 56 * s, y: ky - 56 * s, width: 112 * s, height: 112 * s))
    NSColor.white.setFill()
    knobOuter.fill()
    let knobInner = NSBezierPath(ovalIn: NSRect(x: kx - 27 * s, y: ky - 27 * s, width: 54 * s, height: 54 * s))
    if let kg = NSGradient(starting: colorAt(0), ending: colorAt(0.4)) {
        kg.draw(in: knobInner, angle: -45)
    }

    NSGraphicsContext.restoreGraphicsState()
}

let targets: [(String, Int)] = [
    ("icon_16x16", 16), ("icon_16x16@2x", 32),
    ("icon_32x32", 32), ("icon_32x32@2x", 64),
    ("icon_128x128", 128), ("icon_128x128@2x", 256),
    ("icon_256x256", 256), ("icon_256x256@2x", 512),
    ("icon_512x512", 512), ("icon_512x512@2x", 1024),
]

try? FileManager.default.createDirectory(atPath: outDir, withIntermediateDirectories: true)
for (name, px) in targets {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px,
                               bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true,
                               isPlanar: false, colorSpaceName: .calibratedRGB,
                               bytesPerRow: 0, bitsPerPixel: 0)!
    drawIcon(size: CGFloat(px), to: rep)
    guard let data = rep.representation(using: .png, properties: [:]) else {
        FileHandle.standardError.write("FEHLER: \(name)\n".data(using: .utf8)!); exit(1)
    }
    try! data.write(to: URL(fileURLWithPath: "\(outDir)/\(name).png"))
    print("ok \(name).png (\(px)px)")
}
