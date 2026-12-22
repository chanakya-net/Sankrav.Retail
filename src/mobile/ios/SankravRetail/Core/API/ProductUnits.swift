// Fixed scales from src/backend/tests/contracts/quantity-units-v1.json, including aliases.
enum ProductUnits {
    static let codes = ["PCS", "PKT", "BOX", "DOZ", "PAIR", "SET", "BTL", "BAG", "KG", "G", "L", "ML", "M", "CM"]
    static let scales: [String: Int] = {
        var result: [String: Int] = [:]
        for unit in "PCS PC PIECE PIECES NOS NO NUMBER NUMBERS UNIT UNITS EA EACH".split(separator: " ") {
            result[String(unit)] = 0
        }
        for unit in "PKT PACK PACKS PACKET PACKETS PAC".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "BOX BOXES".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "DOZ DOZEN DOZENS".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "PAIR PAIRS PRS".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "SET SETS".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "BTL BOTTLE BOTTLES".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "BAG BAGS".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "KG KGS KILO KILOS KILOGRAM KILOGRAMS".split(separator: " ") { result[String(unit)] = 3 }
        for unit in "G GM GMS GRAM GRAMS".split(separator: " ") { result[String(unit)] = 0 }
        for unit in "L LTR LTRS LITRE LITRES LITER LITERS".split(separator: " ") { result[String(unit)] = 3 }
        for unit in "ML MLT MILLILITRE MILLILITRES MILLILITER MILLILITERS".split(separator: " ") {
            result[String(unit)] = 0
        }
        for unit in "M MTR MTRS METRE METRES METER METERS".split(separator: " ") { result[String(unit)] = 3 }
        for unit in "CM CMS CENTIMETRE CENTIMETRES CENTIMETER CENTIMETERS".split(separator: " ") {
            result[String(unit)] = 0
        }
        return result
    }()
}
