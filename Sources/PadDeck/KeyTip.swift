import SwiftUI

/// Sozlama oynasi birinchi ochilganda bir marta: hamma joy kulrang, faqat tugma tanlanadigan qator yorug'.
final class KeyTip: ObservableObject {
    static let shared = KeyTip()
    static let key = "keyTipShown"
    @Published var on = false
    /// Qatorning oynadagi o'rni.
    @Published var row = CGRect.zero

    /// Ruxsat hali berilmagan bo'lsa kutadi: avval ruxsat tugmasi ko'rinib tursin.
    func startIfNew() {
        guard !on, Controller.shared.trusted, !Welcome.needed, !UserDefaults.standard.bool(forKey: Self.key) else { return }
        on = true
    }
    func finish() {
        guard on else { return }
        withAnimation(.easeOut(duration: 0.2)) { on = false }
        if Controller.shared.persists { UserDefaults.standard.set(true, forKey: Self.key) }
    }
}

struct KeyTipOverlay: View {
    @ObservedObject var tip: KeyTip

    var body: some View {
        GeometryReader { g in
            let o = g.frame(in: .global).origin
            let hole = tip.row.offsetBy(dx: -o.x, dy: -o.y).insetBy(dx: -10, dy: -7)
            if tip.on, tip.row.height > 0 {
                let dim = Dim(hole: hole)
                ZStack(alignment: .topLeading) {
                    // Teshikdan tugma ro'yxatini bosish mumkin, qolgan joy bosilmaydi.
                    dim.fill(Color(white: 0.22).opacity(0.72), style: FillStyle(eoFill: true)).contentShape(dim, eoFill: true).onTapGesture {}
                    RoundedRectangle(cornerRadius: 10, style: .continuous).strokeBorder(.white, lineWidth: 2)
                        .frame(width: hole.width, height: hole.height).offset(x: hole.minX, y: hole.minY).allowsHitTesting(false)
                    // Qatorning tepasida: pastdagi sozlamalar to'silmaydi.
                    card.frame(width: 340).frame(width: 340, height: 300, alignment: .bottom).offset(x: hole.midX - 170, y: hole.minY - 14 - 300)
                }
                .transition(.opacity)
            }
        }
        .ignoresSafeArea()
        .environment(\.layoutDirection, .leftToRight)
    }

    private var card: some View {
        VStack(spacing: 12) {
            Text(T("Panel qaysi tugmani bosib turganda chiqishini shu yerdan o‘zingiz tanlaysiz", "Здесь можно выбрать, какую клавишу удерживать, чтобы появлялась панель", "Choose here which key to hold to open the panel"))
                .font(.headline).multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
            Button { tip.finish() } label: { Text(T("Tushunarli", "Понятно", "Got it")).padding(.horizontal, 14) }
                .buttonStyle(.borderedProminent).controlSize(.large).keyboardShortcut(.defaultAction)
        }
        .padding(16).frame(maxWidth: .infinity)
        .background(RoundedRectangle(cornerRadius: 16, style: .continuous).fill(.white))
        .overlay(alignment: .bottom) { Image(systemName: "arrowtriangle.down.fill").foregroundStyle(.white).offset(y: 12) }
        .environment(\.colorScheme, .light)
        .shadow(color: .black.opacity(0.35), radius: 18, y: 6)
    }

    struct Dim: Shape {
        let hole: CGRect
        func path(in r: CGRect) -> Path { var p = Path(r); p.addRoundedRect(in: hole, cornerSize: CGSize(width: 10, height: 10), style: .continuous); return p }
    }
}
