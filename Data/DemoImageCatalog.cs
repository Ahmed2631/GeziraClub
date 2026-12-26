namespace GeziraClubDine.Data;

public static class DemoImageCatalog
{
    public const string RestaurantPlaceholderUrl = "/images/placeholders/restaurant-placeholder.svg";
    public const string CafePlaceholderUrl = "/images/placeholders/cafe-placeholder.svg";
    public const string MenuItemPlaceholderUrl = "/images/placeholders/menu-item-placeholder.svg";

    private static readonly Dictionary<string, string> VenueImages = new(StringComparer.OrdinalIgnoreCase)
    {
        // Restaurants (8)
        ["Nile Grill & Mashawi"] = "/images/demo/venues/nile-grill-mashawi.jpg",
        ["Zamalek Trattoria"] = "/images/demo/venues/zamalek-trattoria.jpg",
        ["El Gezira Seafood Pavilion"] = "/images/demo/venues/el-gezira-seafood-pavilion.jpg",
        ["Cairo Smash & Burger Co."] = "/images/demo/venues/cairo-smash-burger-co.jpg",
        ["Nile Garden Grill"] = "/images/demo/venues/nile-garden-grill.jpg",
        ["Lido Italian Kitchen"] = "/images/demo/venues/lido-italian-kitchen.jpg",
        ["Clubhouse Burger"] = "/images/demo/venues/clubhouse-burger.jpg",
        ["Koshary El Nady"] = "/images/demo/venues/koshary-el-nady.jpg",

        // Cafes (8)
        ["Qahwa & Croissant Zamalek"] = "/images/demo/venues/qahwa-croissant-zamalek.jpg",
        ["Lotus Garden Tea & Cafe"] = "/images/demo/venues/lotus-garden-tea-cafe.jpg",
        ["Nile Breeze Juice & Acai Bar"] = "/images/demo/venues/nile-breeze-juice-acai-bar.jpg",
        ["Khedivial Coffee House"] = "/images/demo/venues/khedivial-coffee-house.jpg",
        ["Lotus Cafe"] = "/images/demo/venues/lotus-cafe.jpg",
        ["Tennis Court Cafe"] = "/images/demo/venues/tennis-court-cafe.jpg",
        ["Palm Terrace"] = "/images/demo/venues/palm-terrace.jpg",
        ["Croquet Corner"] = "/images/demo/venues/croquet-corner.jpg"
    };

    private static readonly Dictionary<string, string> MenuItemImages = new(StringComparer.OrdinalIgnoreCase)
    {
        // Nile Grill & Mashawi
        ["Mixed Grill Platter"] = "/images/demo/items/mixed-grill.jpg",
        ["Charcoal Veal Kofta"] = "/images/demo/items/kofta.jpg",
        ["Lamb Chops (Riyash)"] = "/images/demo/items/lamb-chops.jpg",
        ["Shish Tawook Platter"] = "/images/demo/items/shish-tawook.jpg",
        ["Hawawshi Baladi"] = "/images/demo/items/hawawshi.jpg",
        ["Grilled Ribeye Steak"] = "/images/demo/items/ribeye-steak.jpg",
        ["Molokhia with Half Chicken"] = "/images/demo/items/molokhia-chicken.jpg",
        ["Oriental Mezzeh Platter"] = "/images/demo/items/mezzeh-platter.jpg",
        ["Fattoush & Pomegranate Salad"] = "/images/demo/items/fattoush-salad.jpg",
        ["Om Ali with Roasted Nuts"] = "/images/demo/items/om-ali.jpg",

        // Zamalek Trattoria
        ["Margherita DOP Pizza"] = "/images/demo/items/margherita-pizza.jpg",
        ["Truffle & Wild Mushroom Pizza"] = "/images/demo/items/mushroom-pizza.jpg",
        ["Pepperoni & Hot Honey Pizza"] = "/images/demo/items/pepperoni-pizza.jpg",
        ["Chicken Alfredo Fettuccine"] = "/images/demo/items/fettuccine-alfredo.jpg",
        ["Beef Lasagna al Forno"] = "/images/demo/items/beef-lasagna.jpg",
        ["Penne Arrabbiata"] = "/images/demo/items/penne-arrabbiata.jpg",
        ["Grilled Salmon Risotto"] = "/images/demo/items/salmon-risotto.jpg",
        ["Burrata & Heirloom Tomato Salad"] = "/images/demo/items/burrata-salad.jpg",
        ["Garlic Parmesan Focaccia"] = "/images/demo/items/garlic-focaccia.jpg",
        ["Classic Tiramisu"] = "/images/demo/items/tiramisu.jpg",

        // El Gezira Seafood Pavilion
        ["Grilled Sea Bass Singari"] = "/images/demo/items/grilled-sea-bass.jpg",
        ["Butterfly Garlic Butter Shrimp"] = "/images/demo/items/garlic-butter-shrimp.jpg",
        ["Crispy Fried Calamari"] = "/images/demo/items/fried-calamari.jpg",
        ["Alexandrian Seafood Soup"] = "/images/demo/items/seafood-soup.jpg",
        ["Sayadeya Fish & Spiced Rice"] = "/images/demo/items/sayadeya-fish.jpg",
        ["Mixed Seafood Clay Tagine"] = "/images/demo/items/seafood-tagine.jpg",
        ["Grilled Salmon Fillet"] = "/images/demo/items/grilled-salmon.jpg",
        ["Smoked Herring (Renga) Salad"] = "/images/demo/items/herring-salad.jpg",
        ["Tahini & Pickled Eggplant Trio"] = "/images/demo/items/tahini-eggplant.jpg",
        ["Crispy Kunafa with Cream"] = "/images/demo/items/kunafa-cream.jpg",

        // Cairo Smash & Burger Co.
        ["Classic Double Smash Burger"] = "/images/demo/items/double-smash-burger.jpg",
        ["Truffle Swiss Mushroom Burger"] = "/images/demo/items/mushroom-burger.jpg",
        ["Spicy Jalapeno Crunch Burger"] = "/images/demo/items/jalapeno-burger.jpg",
        ["Crispy Buttermilk Chicken Burger"] = "/images/demo/items/crispy-chicken-burger.jpg",
        ["Smoked Brisket Philly Sandwich"] = "/images/demo/items/philly-cheesesteak.jpg",
        ["Loaded Cheese & Beef Fries"] = "/images/demo/items/loaded-fries.jpg",
        ["Truffle Parmesan Fries"] = "/images/demo/items/truffle-fries.jpg",
        ["Buffalo Chicken Wings (8 pcs)"] = "/images/demo/items/buffalo-wings.jpg",
        ["Grilled Chicken Caesar Salad"] = "/images/demo/items/caesar-salad.jpg",
        ["Warm Chocolate Brownie Sundae"] = "/images/demo/items/brownie-sundae.jpg",

        // Qahwa & Croissant Zamalek
        ["Spanish Latte (Iced or Hot)"] = "/images/demo/items/spanish-latte.jpg",
        ["Flat White"] = "/images/demo/items/flat-white.jpg",
        ["Double Espresso"] = "/images/demo/items/espresso.jpg",
        ["Caramel Macchiato"] = "/images/demo/items/caramel-macchiato.jpg",
        ["Ceremonial Matcha Latte"] = "/images/demo/items/matcha-latte.jpg",
        ["Classic French Butter Croissant"] = "/images/demo/items/butter-croissant.jpg",
        ["Pistachio Filled Croissant"] = "/images/demo/items/pistachio-croissant.jpg",
        ["Smoked Turkey & Gruyere Croissant"] = "/images/demo/items/turkey-croissant.jpg",
        ["Avocado Sourdough Toast"] = "/images/demo/items/avocado-toast.jpg",
        ["San Sebastian Burnt Cheesecake"] = "/images/demo/items/san-sebastian-cheesecake.jpg",

        // Lotus Garden Tea & Cafe
        ["Cardamom Turkish Coffee"] = "/images/demo/items/turkish-coffee.jpg",
        ["Moroccan Fresh Mint Tea Pot"] = "/images/demo/items/mint-tea.jpg",
        ["Iced Karkadeh Cooler"] = "/images/demo/items/iced-hibiscus.jpg",
        ["Classic Sahlab with Nuts"] = "/images/demo/items/sahlab.jpg",
        ["English Breakfast Tea Pot"] = "/images/demo/items/black-tea.jpg",
        ["Cinnamon Apple Crumble Tart"] = "/images/demo/items/apple-crumble.jpg",
        ["Egyptian Basbousa with Qishta"] = "/images/demo/items/basbousa.jpg",
        ["Grilled Halloumi & Pesto Panini"] = "/images/demo/items/halloumi-sandwich.jpg",
        ["Fresh Orange & Carrot Juice"] = "/images/demo/items/orange-carrot-juice.jpg",
        ["English Scones with Clotted Cream"] = "/images/demo/items/scones.jpg",

        // Nile Breeze Juice & Acai Bar
        ["Classic Brazilian Acai Bowl"] = "/images/demo/items/acai-bowl.jpg",
        ["Ismailia Mango & Passionfruit Smoothie"] = "/images/demo/items/mango-smoothie.jpg",
        ["Peanut Butter Chocolate Protein Shake"] = "/images/demo/items/protein-shake.jpg",
        ["Green Detox Cold-Pressed Juice"] = "/images/demo/items/green-juice.jpg",
        ["Sugarcane & Fresh Lemon Cooler"] = "/images/demo/items/sugarcane-juice.jpg",
        ["Iced Matcha Coconut Water"] = "/images/demo/items/iced-matcha.jpg",
        ["Greek Yogurt Berry Parfait"] = "/images/demo/items/yogurt-parfait.jpg",
        ["Grilled Chicken Quinoa Wrap"] = "/images/demo/items/chicken-wrap.jpg",
        ["Oat & Dark Chocolate Energy Bites"] = "/images/demo/items/energy-bites.jpg",
        ["Fresh Seasonal Fruit Platter"] = "/images/demo/items/fruit-platter.jpg",

        // Khedivial Coffee House
        ["Hazelnut Turkish Coffee"] = "/images/demo/items/hazelnut-turkish-coffee.jpg",
        ["Iced White Chocolate Mocha"] = "/images/demo/items/iced-white-mocha.jpg",
        ["Classic Cappuccino"] = "/images/demo/items/cappuccino.jpg",
        ["Cold Brew Citrus Tonic"] = "/images/demo/items/cold-brew-tonic.jpg",
        ["Fresh Lemon Mint Frappe"] = "/images/demo/items/lemon-mint.jpg",
        ["Belgian Lotus Biscoff Waffle"] = "/images/demo/items/biscoff-waffle.jpg",
        ["Nutella & Strawberry Crepe"] = "/images/demo/items/strawberry-crepe.jpg",
        ["Pistachio Baklava Plate"] = "/images/demo/items/baklava.jpg",
        ["Smoked Salmon Cream Cheese Bagel"] = "/images/demo/items/salmon-bagel.jpg",
        ["Warm Date Cake with Caramel"] = "/images/demo/items/date-cake.jpg",

        // Nile Garden Grill
        ["Lentil Soup"] = "/images/demo/items/lentil-soup.jpg",
        ["Hummus"] = "/images/demo/items/hummus.jpg",
        ["Baba Ghanoush"] = "/images/demo/items/baba-ghanoush.jpg",
        ["Kofta Platter"] = "/images/demo/items/kofta.jpg",
        ["Shish Tawook"] = "/images/demo/items/shish-tawook.jpg",
        ["Mixed Grill"] = "/images/demo/items/mixed-grill.jpg",
        ["Grilled Lamb Chops"] = "/images/demo/items/lamb-chops.jpg",
        ["Rice with Vermicelli"] = "/images/demo/items/vermicelli-rice.jpg",
        ["Om Ali"] = "/images/demo/items/om-ali.jpg",
        ["Lemon Mint"] = "/images/demo/items/lemon-mint.jpg",

        // Lido Italian Kitchen
        ["Bruschetta"] = "/images/demo/items/bruschetta.jpg",
        ["Caesar Salad"] = "/images/demo/items/caesar-salad.jpg",
        ["Mushroom Soup"] = "/images/demo/items/mushroom-soup.jpg",
        ["Margherita Pizza"] = "/images/demo/items/margherita-pizza.jpg",
        ["Pepperoni Pizza"] = "/images/demo/items/pepperoni-pizza.jpg",
        ["Fettuccine Alfredo"] = "/images/demo/items/fettuccine-alfredo.jpg",
        ["Chicken Parmesan"] = "/images/demo/items/chicken-parmesan.jpg",
        ["Tiramisu"] = "/images/demo/items/tiramisu.jpg",
        ["Fresh Orange Juice"] = "/images/demo/items/orange-juice.jpg",

        // Clubhouse Burger
        ["French Fries"] = "/images/demo/items/french-fries.jpg",
        ["Onion Rings"] = "/images/demo/items/onion-rings.jpg",
        ["Chicken Wings"] = "/images/demo/items/buffalo-wings.jpg",
        ["Classic Beef Burger"] = "/images/demo/items/classic-beef-burger.jpg",
        ["Cheese Burger"] = "/images/demo/items/cheeseburger.jpg",
        ["Mushroom Burger"] = "/images/demo/items/mushroom-burger.jpg",
        ["Crispy Chicken Sandwich"] = "/images/demo/items/crispy-chicken-burger.jpg",
        ["Club Sandwich"] = "/images/demo/items/club-sandwich.jpg",
        ["Brownie with Ice Cream"] = "/images/demo/items/brownie-sundae.jpg",
        ["Soft Drink"] = "/images/demo/items/soft-drink.jpg",

        // Koshary El Nady
        ["Small Koshary"] = "/images/demo/items/koshary.jpg",
        ["Large Koshary"] = "/images/demo/items/koshary.jpg",
        ["Macarona Bechamel"] = "/images/demo/items/macarona-bechamel.jpg",
        ["Alexandrian Liver Sandwich"] = "/images/demo/items/liver-sandwich.jpg",
        ["Sausage Sandwich"] = "/images/demo/items/sausage-sandwich.jpg",
        ["Extra Daqqa"] = "/images/demo/items/daqqa-sauce.jpg",
        ["Tahini Salad"] = "/images/demo/items/tahini-salad.jpg",
        ["Rice Pudding"] = "/images/demo/items/rice-pudding.jpg",
        ["Mahalabia"] = "/images/demo/items/mahalabia.jpg",
        ["Tamarind Juice"] = "/images/demo/items/tamarind-juice.jpg",

        // Lotus Cafe
        ["Espresso"] = "/images/demo/items/espresso.jpg",
        ["Cappuccino"] = "/images/demo/items/cappuccino.jpg",
        ["Cafe Latte"] = "/images/demo/items/cafe-latte.jpg",
        ["Turkish Coffee"] = "/images/demo/items/turkish-coffee.jpg",
        ["Mint Tea"] = "/images/demo/items/mint-tea.jpg",
        ["Iced Latte"] = "/images/demo/items/iced-latte.jpg",
        ["Mango Juice"] = "/images/demo/items/mango-juice.jpg",
        ["Butter Croissant"] = "/images/demo/items/butter-croissant.jpg",
        ["Cheesecake"] = "/images/demo/items/cheesecake.jpg",
        ["Turkey Sandwich"] = "/images/demo/items/turkey-sandwich.jpg",

        // Tennis Court Cafe
        ["Americano"] = "/images/demo/items/americano.jpg",
        ["Hot Chocolate"] = "/images/demo/items/hot-chocolate.jpg",
        ["Strawberry Smoothie"] = "/images/demo/items/strawberry-smoothie.jpg",
        ["Banana Milkshake"] = "/images/demo/items/banana-milkshake.jpg",
        ["Mineral Water"] = "/images/demo/items/mineral-water.jpg",
        ["Granola Yogurt Bowl"] = "/images/demo/items/granola-yogurt-bowl.jpg",
        ["Grilled Halloumi Sandwich"] = "/images/demo/items/halloumi-sandwich.jpg",
        ["Chicken Caesar Wrap"] = "/images/demo/items/chicken-wrap.jpg",
        ["Blueberry Muffin"] = "/images/demo/items/blueberry-muffin.jpg",

        // Palm Terrace
        ["Sahlab"] = "/images/demo/items/sahlab.jpg",
        ["Hibiscus Tea"] = "/images/demo/items/hibiscus-tea.jpg",
        ["Anise Tea"] = "/images/demo/items/anise-tea.jpg",
        ["Sugarcane Juice"] = "/images/demo/items/sugarcane-juice.jpg",
        ["Guava Juice"] = "/images/demo/items/guava-juice.jpg",
        ["Iced Hibiscus"] = "/images/demo/items/iced-hibiscus.jpg",
        ["Basbousa"] = "/images/demo/items/basbousa.jpg",
        ["Konafa with Cream"] = "/images/demo/items/kunafa-cream.jpg",
        ["Fruit Salad"] = "/images/demo/items/fruit-salad.jpg",
        ["Feteer with Honey"] = "/images/demo/items/feteer-honey.jpg",

        // Croquet Corner
        ["French Coffee"] = "/images/demo/items/french-coffee.jpg",
        ["Mocha"] = "/images/demo/items/mocha.jpg",
        ["Green Tea"] = "/images/demo/items/green-tea.jpg",
        ["Iced Americano"] = "/images/demo/items/iced-americano.jpg",
        ["Frappuccino"] = "/images/demo/items/frappuccino.jpg",
        ["Chocolate Croissant"] = "/images/demo/items/chocolate-croissant.jpg",
        ["Cinnamon Roll"] = "/images/demo/items/cinnamon-roll.jpg",
        ["Chocolate Cake"] = "/images/demo/items/chocolate-cake.jpg",
        ["Waffle with Nutella"] = "/images/demo/items/nutella-waffle.jpg",
        ["Cheese Toast"] = "/images/demo/items/cheese-toast.jpg"
    };

    public static IReadOnlyDictionary<string, string> AllVenueImages => VenueImages;
    public static IReadOnlyDictionary<string, string> AllMenuItemImages => MenuItemImages;

    public static string GetVenuePlaceholder(string? category) =>
        string.Equals(category?.Trim(), "Cafe", StringComparison.OrdinalIgnoreCase)
            ? CafePlaceholderUrl
            : RestaurantPlaceholderUrl;

    public static string? GetVenueImage(string? venueName)
    {
        if (string.IsNullOrWhiteSpace(venueName)) return null;
        return VenueImages.TryGetValue(venueName.Trim(), out var url) ? url : null;
    }

    public static bool TryGetVenueImage(string? venueName, out string imageUrl)
    {
        imageUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(venueName)) return false;
        if (VenueImages.TryGetValue(venueName.Trim(), out var url))
        {
            imageUrl = url;
            return true;
        }
        return false;
    }

    public static string? GetMenuItemImage(string? itemName)
    {
        if (string.IsNullOrWhiteSpace(itemName)) return null;
        return MenuItemImages.TryGetValue(itemName.Trim(), out var url) ? url : null;
    }

    public static bool TryGetMenuItemImage(string? itemName, out string imageUrl)
    {
        imageUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(itemName)) return false;
        if (MenuItemImages.TryGetValue(itemName.Trim(), out var url))
        {
            imageUrl = url;
            return true;
        }
        return false;
    }
}
