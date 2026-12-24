import Foundation
import PadCore

nonisolated(unsafe) var failures = 0
nonisolated(unsafe) var checks = 0
func check(_ ok: Bool, line: Int = #line) {
    checks += 1
    if !ok { failures += 1; if failures < 20 { print("  XATO Tests.swift:\(line)") } }
}
func run(_ name: String, _ f: () -> Void) {
    let before = failures; f(); print(failures == before ? "  ok   " : "  FAIL ", name)
}
let only = CommandLine.arguments.dropFirst().first
if only == nil || only == "ZoneTests" {
    print("ZoneTests")
    let s = ZoneTests()
    run("zones") { s.zones() }
    run("rectsMatchHitTest") { s.rectsMatchHitTest() }
}
if only == nil || only == "EngineTests" {
    print("EngineTests")
    let s = EngineTests()
    run("volumeUpAndDown") { s.volumeUpAndDown() }
    run("tapDoesNotChangeLevel") { s.tapDoesNotChangeLevel() }
    run("volumeStaysCapturedOutsideZone") { s.volumeStaysCapturedOutsideZone() }
    run("absolute") { s.absolute() }
    run("seekSwipeAndTap") { s.seekSwipeAndTap() }
    run("buttons") { s.buttons() }
    run("otherLayouts") { s.otherLayouts() }
    run("releaseCancels") { s.releaseCancels() }
    run("inactiveIsSilent") { s.inactiveIsSilent() }
    run("restingFingerIgnored") { s.restingFingerIgnored() }
    run("staleTouchNotIgnored") { s.staleTouchNotIgnored() }
    run("secondFingerAndDeviceIgnored") { s.secondFingerAndDeviceIgnored() }
    run("tapInCenterIsNotShape") { s.tapInCenterIsNotShape() }
    run("fuzz") { s.fuzz() }
}
if only == nil || only == "ShapeTests" {
    print("ShapeTests")
    let s = ShapeTests()
    run("scribbleRejected") { s.scribbleRejected() }
    run("degenerate") { s.degenerate() }
    for shape in PadShape.allCases where only == nil { run("accuracy \(shape)") { s.accuracy(shape) } }
}
if let o = only, let shape = PadShape(rawValue: o) { run("accuracy \(shape)") { ShapeTests().accuracy(shape) } }
print("\(checks) tekshiruv, \(failures) xato")
exit(failures == 0 && checks > 0 ? 0 : 1)
