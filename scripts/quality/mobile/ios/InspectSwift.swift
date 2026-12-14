import Foundation
import SwiftParser
import SwiftSyntax

struct Issue: Encodable {
    let rule: String
    let line: Int
    let column: Int
}

struct Result: Encodable {
    let file: String
    var issues: [Issue] = []
}

struct Catalog: Decodable {
    struct Entry: Decodable {}
    let strings: [String: Entry]
}

struct Limits {
    let lines: Int
    let parameters: Int
    let depth: Int
}

struct Source {
    let file: String
    let tree: SourceFileSyntax
    let feature: String?
    let isTest: Bool
    let isTheme: Bool
    let isView: Bool

    init(path: String) throws {
        file = path
        tree = Parser.parse(source: try String(contentsOfFile: path, encoding: .utf8))
        feature = path.components(separatedBy: "/Features/").dropFirst().first?.components(separatedBy: "/").first
        isTest = path.contains("Tests/") || path.contains("/Tests/")
        isTheme = path.contains("/Theme/") || path.contains("/Accessibility/")
        isView = path.hasSuffix("View.swift") || tree.statements.contains {
            $0.item.as(ImportDeclSyntax.self)?.path.trimmedDescription == "SwiftUI"
        }
    }

    var declaredTypes: [String] {
        tree.statements.compactMap { statement in
            let item = statement.item
            if let type = item.as(StructDeclSyntax.self) { return type.name.text }
            if let type = item.as(ClassDeclSyntax.self) { return type.name.text }
            if let type = item.as(EnumDeclSyntax.self) { return type.name.text }
            if let type = item.as(ActorDeclSyntax.self) { return type.name.text }
            if let type = item.as(ProtocolDeclSyntax.self) { return type.name.text }
            return nil
        }
    }
}

struct Inspector {
    let source: Source
    let limits: Limits
    let locations: SourceLocationConverter
    let catalog: Catalog
    let peers: Set<String>
    var result: Result
    let controls: Set<SyntaxKind> = [
        .ifExpr, .guardStmt, .forStmt, .whileStmt, .repeatStmt, .switchExpr, .catchClause
    ]
    let labels = [
        "Text", "Button", "TextField", "SecureField", "Label", "Toggle", "Picker", "Section", "Link", "Menu",
        "alert", "confirmationDialog", "navigationTitle", "accessibilityLabel", "accessibilityHint", "ProgressView",
        "FormField", "Notice", "MainAction", "LinkAction", "ChoiceRow", "LocalizedStringKey", "Heading", "Fact"
    ]
    let surfaces = [
        "spacing", "width", "height", "minWidth", "minHeight", "maxWidth", "maxHeight",
        "size", "cornerRadius", "radius", "lineWidth", "length", "minLength"
    ]

    init(source: Source, limits: Limits, types: [String: Set<String>], catalog: Catalog) {
        self.source = source
        self.catalog = catalog
        self.limits = limits
        locations = SourceLocationConverter(fileName: source.file, tree: source.tree)
        result = Result(file: source.file)
        if let owner = source.feature {
            let other = types.filter { $0.key != owner }.values.flatMap { $0 }
            peers = Set(other).subtracting(types[owner, default: []])
        } else {
            peers = []
        }
    }

    mutating func report(_ node: some SyntaxProtocol, _ rule: String) {
        let location = locations.location(for: node.positionAfterSkippingLeadingTrivia)
        result.issues.append(Issue(rule: rule, line: location.line, column: location.column))
    }

    mutating func measure(_ node: Syntax, _ parameters: Int) {
        let start = locations.location(for: node.positionAfterSkippingLeadingTrivia)
        let end = locations.location(for: node.endPositionBeforeTrailingTrivia)
        if end.line - start.line + 1 > limits.lines { report(node, "max-lines-per-function") }
        if parameters > limits.parameters { report(node, "max-params") }
    }

    private func onlyValuesAndSeparators(_ literal: StringLiteralExprSyntax) -> Bool {
        let separated = literal.segments.contains { $0.is(ExpressionSegmentSyntax.self) }
        return separated && literal.segments.allSatisfy { segment in
            guard let text = segment.as(StringSegmentSyntax.self) else { return true }
            return text.content.text.allSatisfy { $0.isWhitespace || $0.isPunctuation }
        }
    }

    mutating func inspectCall(_ call: FunctionCallExprSyntax) {
        let callable = call.calledExpression
        let name = callable.as(MemberAccessExprSyntax.self)?.declName.baseName.text
            ?? callable.as(DeclReferenceExprSyntax.self)?.baseName.text
        guard let name else { return }
        if ["print", "debugPrint", "NSLog", "os_log", "dump", "Logger"].contains(name)
            || callable.trimmedDescription.range(of: #"\b(?:logger|Logger|os_log)\."#, options: .regularExpression) != nil {
            report(call, "unsafe-log")
        }
        if source.isTest { return }
        if !source.isTheme && ["Color", "UIColor", "Font", "UIFont"].contains(name) {
            report(call, "literal-theme")
        }
        guard source.isView else { return }
        for argument in call.arguments {
            let value = argument.expression
            if labels.contains(name), let literal = value.as(StringLiteralExprSyntax.self),
                !literal.segments.isEmpty, argument.label?.text != "systemImage" {
                let key = literal.segments.trimmedDescription
                if !onlyValuesAndSeparators(literal) && (argument.label?.text == "verbatim" || catalog.strings[key] == nil) {
                    report(value, "unlocalized")
                }
            }
            guard !source.isTheme else { continue }
            if value.is(IntegerLiteralExprSyntax.self) || value.is(FloatLiteralExprSyntax.self) {
                if surfaces.contains(argument.label?.text ?? "") || ["padding", "cornerRadius", "offset"].contains(name) {
                    report(value, "literal-theme")
                }
            }
            if name == "font" && (value.trimmedDescription.hasPrefix(".system(") || value.trimmedDescription.hasPrefix(".custom(")) {
                report(value, "literal-theme")
            }
            if ["foregroundStyle", "foregroundColor", "background", "tint"].contains(name),
                [".red", ".green", ".blue", ".black", ".white", ".gray", ".orange", ".yellow", ".purple"]
                    .contains(value.trimmedDescription) {
                report(value, "literal-theme")
            }
        }
    }

    mutating func inspectReference(_ node: Syntax, name: String) {
        if peers.contains(name) { report(node, "feature-import") }
        if source.isView && ["URLSession", "URLRequest", "SQLite", "GRDB", "NSManagedObjectContext", "SQLite3"].contains(name) {
            report(node, "view-io")
        }
        if source.isView && name.hasPrefix("sqlite3_") { report(node, "view-io") }
    }

    mutating func inspectArchitecture(_ node: Syntax) {
        if let call = node.as(FunctionCallExprSyntax.self) { inspectCall(call) }
        if source.isTest { return }
        if !source.isTheme, let member = node.as(MemberAccessExprSyntax.self),
            let base = member.base?.as(DeclReferenceExprSyntax.self)?.baseName.text,
            ["Color", "UIColor", "Font", "UIFont"].contains(base) {
            report(node, "literal-theme")
        }
        if let type = node.as(IdentifierTypeSyntax.self) { inspectReference(node, name: type.name.text) }
        if let reference = node.as(DeclReferenceExprSyntax.self) { inspectReference(node, name: reference.baseName.text) }
        if let declaration = node.as(ImportDeclSyntax.self) {
            let name = declaration.path.trimmedDescription
            if let feature = source.feature, name.hasSuffix("Feature"), name != feature + "Feature" {
                report(node, "feature-import")
            }
            if source.isView && ["SQLite3", "GRDB", "CoreData", "SwiftData", "Alamofire"].contains(name) { report(node, "view-io") }
        }
    }

    mutating func inspect(_ node: Syntax, depth: Int) {
        var level = depth
        if let method = node.as(FunctionDeclSyntax.self) {
            measure(node, method.signature.parameterClause.parameters.count)
            level = 0
        }
        if let initializer = node.as(InitializerDeclSyntax.self) {
            measure(node, initializer.signature.parameterClause.parameters.count)
            level = 0
        }
        if controls.contains(node.kind) && !(node.kind == .ifExpr && node.parent?.kind == .ifExpr) {
            level += 1
            if level > limits.depth { report(node, "max-depth") }
        }
        inspectArchitecture(node)
        for child in node.children(viewMode: .sourceAccurate) { inspect(child, depth: level) }
    }
}

guard CommandLine.arguments.count >= 5, let lines = Int(CommandLine.arguments[1]),
    let parameters = Int(CommandLine.arguments[2]), let depth = Int(CommandLine.arguments[3])
else { exit(2) }

let limits = Limits(lines: lines, parameters: parameters, depth: depth)
let catalogPath = "src/mobile/ios/SankravRetail/Resources/Localizable.xcstrings"
let catalog = try JSONDecoder().decode(Catalog.self, from: Data(contentsOf: URL(fileURLWithPath: catalogPath)))
let sources = try CommandLine.arguments.dropFirst(4).map { try Source(path: $0) }
var types: [String: Set<String>] = [:]
for source in sources where !source.isTest {
    if let feature = source.feature { types[feature, default: []].formUnion(source.declaredTypes) }
}
let encoder = JSONEncoder()
for source in sources {
    var inspector = Inspector(source: source, limits: limits, types: types, catalog: catalog)
    if source.tree.hasError { inspector.report(source.tree, "parse-error") }
    inspector.inspect(Syntax(source.tree), depth: 0)
    print(String(decoding: try encoder.encode(inspector.result), as: UTF8.self))
}
