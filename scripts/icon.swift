import AppKit
// Ilova belgisi: to'q trackpad va rangli chetlar.
let out = CommandLine.arguments[1]
func draw(_ px: Int) -> Data {
    let r = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: r)
    let c = NSGraphicsContext.current!.cgContext; c.scaleBy(x: CGFloat(px) / 1024, y: CGFloat(px) / 1024)
    let bg = NSBezierPath(roundedRect: CGRect(x: 100, y: 100, width: 824, height: 824), xRadius: 186, yRadius: 186)
    NSGradient(colors: [NSColor(red: 0.09, green: 0.10, blue: 0.16, alpha: 1), NSColor(red: 0.20, green: 0.23, blue: 0.36, alpha: 1)])!.draw(in: bg, angle: 90)
    func bar(_ f: CGRect, _ col: NSColor) {
        c.saveGState(); c.setShadow(offset: .zero, blur: 46 * CGFloat(px) / 1024, color: col.cgColor); col.setFill()
        NSBezierPath(roundedRect: f, xRadius: 34, yRadius: 34).fill(); c.restoreGState()
    }
    bar(CGRect(x: 210, y: 660, width: 604, height: 100), NSColor(red: 1, green: 0.5, blue: 0.16, alpha: 1))
    bar(CGRect(x: 210, y: 270, width: 90, height: 350), NSColor(red: 1, green: 0.8, blue: 0.16, alpha: 1))
    bar(CGRect(x: 724, y: 270, width: 90, height: 350), NSColor(red: 0.1, green: 0.88, blue: 0.8, alpha: 1))
    bar(CGRect(x: 340, y: 270, width: 344, height: 90), NSColor(red: 0.22, green: 0.9, blue: 0.42, alpha: 1))
    c.setShadow(offset: .zero, blur: 40 * CGFloat(px) / 1024, color: NSColor(red: 0.42, green: 0.62, blue: 1, alpha: 1).cgColor)
    NSColor.white.setStroke(); let o = NSBezierPath(ovalIn: CGRect(x: 427, y: 425, width: 170, height: 170)); o.lineWidth = 30; o.stroke()
    return r.representation(using: .png, properties: [:])!
}
for s in [16, 32, 128, 256, 512] {
    try! draw(s).write(to: URL(filePath: "\(out)/icon_\(s)x\(s).png"))
    try! draw(s * 2).write(to: URL(filePath: "\(out)/icon_\(s)x\(s)@2x.png"))
}
