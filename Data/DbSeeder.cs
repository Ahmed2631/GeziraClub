using System.Text.RegularExpressions;
using GeziraClubDine.Models;
using GeziraClubDine.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GeziraClubDine.Data;

public static class DbSeeder
{
    private static readonly string[] LegacyStarterVenueNames =
    {
        "Clubhouse Terrace Grill",
        "Zamalek Roasters Cafe",
        "Poolside Cabana Kitchen",
        "Tennis Court Vitality Bar"
    };

    public static void Seed(
        AppDbContext db,
        string? contentRootPath = null,
        IConfiguration? config = null,
        IPasswordHashingService? passwordHasher = null)
    {
        var connectionString = db.Database.GetConnectionString();
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            var builder = new SqliteConnectionStringBuilder(connectionString);
            if (!string.IsNullOrWhiteSpace(builder.DataSource) &&
                !builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
            {
                var targetDbPath = Path.GetFullPath(builder.DataSource);
                var dbDir = Path.GetDirectoryName(targetDbPath);
                if (!string.IsNullOrEmpty(dbDir))
                    Directory.CreateDirectory(dbDir);

                // Seamlessly migrate legacy database if target DB does not exist yet
                if (!File.Exists(targetDbPath) && !string.IsNullOrWhiteSpace(contentRootPath))
                {
                    var legacyCandidates = new[]
                    {
                        Path.GetFullPath(Path.Combine(contentRootPath, "App_Data", "gezira_club_dine.db")),
                        Path.GetFullPath(Path.Combine(contentRootPath, "bin", "gezira_club_dine.db"))
                    };

                    var sourceDb = legacyCandidates
                        .Where(p => !string.Equals(p, targetDbPath, StringComparison.OrdinalIgnoreCase) && File.Exists(p))
                        .OrderByDescending(File.GetLastWriteTimeUtc)
                        .FirstOrDefault();

                    if (sourceDb != null)
                    {
                        try
                        {
                            File.Copy(sourceDb, targetDbPath, overwrite: false);
                        }
                        catch
                        {
                            // Proceed with fresh database if legacy file cannot be copied
                        }
                    }
                }
            }
        }

        ApplyMigrations(db);

        // Enable WAL mode & busy timeout to prevent SQLite "database is locked" crashes under concurrent reads/writes
        try
        {
            db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
            db.Database.ExecuteSqlRaw("PRAGMA busy_timeout=5000;");
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys=ON;");
        }
        catch
        {
            // Ignore pragma failures on in-memory or restricted providers
        }

        SeedRestaurants(db, contentRootPath);
        SeedBannerAds(db);
        SeedAccounts(db, config, passwordHasher ?? new PasswordHashingService());
        SeedVenuePaymentDetails(db);
        SeedSiteSettings(db);
    }

    private static readonly string[] LegacyTestUploadFileNames =
    {
        "e04d04a5fe344c2ea27134e0771961a7.png",
        "ba33ec54c421439db1268309911cb16b.png",
        "024a40c33b814a18ba242388268b4c67.png",
        "8986864099c64979b2aa8fbc6884ce03.png",
        "c85ffa20ad8c4424935b992084ca3d27.png"
    };

    private static void ApplyMigrations(AppDbContext db)
    {
        if (!db.Database.IsRelational())
        {
            db.Database.EnsureCreated();
            return;
        }

        // Safely baseline pre-existing EnsureCreated() SQLite databases so Migrate() can add new columns
        // without failing on already-existing tables.
        try
        {
            var connection = db.Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;
            if (shouldClose) connection.Open();
            try
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name IN ('ClubOrders','__EFMigrationsHistory');";
                var existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        existingTables.Add(reader.GetString(0));
                }

                if (existingTables.Contains("ClubOrders") && !existingTables.Contains("__EFMigrationsHistory"))
                {
                    var hasIsDeleted = false;
                    using (var pragmaCmd = connection.CreateCommand())
                    {
                        pragmaCmd.CommandText = "PRAGMA table_info('ClubOrders');";
                        using var pragmaReader = pragmaCmd.ExecuteReader();
                        while (pragmaReader.Read())
                        {
                            if (string.Equals(pragmaReader.GetString(1), "IsDeleted", StringComparison.OrdinalIgnoreCase))
                            {
                                hasIsDeleted = true;
                                break;
                            }
                        }
                    }

                    using var createHistoryCmd = connection.CreateCommand();
                    createHistoryCmd.CommandText =
                        "CREATE TABLE \"__EFMigrationsHistory\" (\"MigrationId\" TEXT NOT NULL CONSTRAINT \"PK___EFMigrationsHistory\" PRIMARY KEY, \"ProductVersion\" TEXT NOT NULL);";
                    createHistoryCmd.ExecuteNonQuery();

                    using var insertInitCmd = connection.CreateCommand();
                    insertInitCmd.CommandText =
                        "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('20261224000000_InitialCreate', '10.0.16');";
                    insertInitCmd.ExecuteNonQuery();

                    if (hasIsDeleted)
                    {
                        using var insertSoftDelCmd = connection.CreateCommand();
                        insertSoftDelCmd.CommandText =
                            "INSERT INTO \"__EFMigrationsHistory\" (\"MigrationId\", \"ProductVersion\") VALUES ('20261225000000_AddOrderSoftDelete', '10.0.16');";
                        insertSoftDelCmd.ExecuteNonQuery();
                    }
                }
            }
            finally
            {
                if (shouldClose) connection.Close();
            }
        }
        catch
        {
            // Fall through to Migrate() which will surface any real database error
        }

        db.Database.Migrate();
    }

    private static void SeedRestaurants(AppDbContext db, string? contentRootPath)
    {
        var demoVenues = BuildCairoDemoVenues();
        foreach (var venue in demoVenues)
        {
            venue.LogoUrl = DemoImageCatalog.GetVenueImage(venue.Name);
            foreach (var item in venue.MenuItems)
            {
                item.ImageUrl = DemoImageCatalog.GetMenuItemImage(item.Name);
            }
        }

        var demoNames = demoVenues
            .Select(v => v.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingRestaurants = db.Restaurants.ToList();
        var hasAnyDemoVenue = existingRestaurants.Any(r => demoNames.Contains(r.Name));

        // Seed when the DB is empty, or migrate once from the 4 legacy starter venues to the 16 Cairo demo venues
        if (existingRestaurants.Count == 0 || !hasAnyDemoVenue)
        {
            if (existingRestaurants.Count > 0)
            {
                var orderedRestaurantIds = db.ClubOrders
                    .Select(o => o.RestaurantId)
                    .Distinct()
                    .ToHashSet();

                var legacyToRemove = existingRestaurants
                    .Where(r => LegacyStarterVenueNames.Contains(r.Name, StringComparer.OrdinalIgnoreCase)
                                && !orderedRestaurantIds.Contains(r.Id))
                    .ToList();

                if (legacyToRemove.Count > 0)
                {
                    db.Restaurants.RemoveRange(legacyToRemove);
                    db.SaveChanges();
                }
            }

            var currentNames = db.Restaurants
                .Select(r => r.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var venuesToAdd = demoVenues
                .Where(v => !currentNames.Contains(v.Name))
                .ToList();

            if (venuesToAdd.Count > 0)
            {
                db.Restaurants.AddRange(venuesToAdd);
                db.SaveChanges();
            }
        }

        BackfillDemoImages(db, contentRootPath);
    }

    private static void BackfillDemoImages(AppDbContext db, string? contentRootPath)
    {
        var webRoot = string.IsNullOrWhiteSpace(contentRootPath)
            ? null
            : Path.Combine(contentRootPath, "wwwroot");

        var restaurants = db.Restaurants
            .Include(r => r.MenuItems)
            .ToList();

        var changed = false;
        foreach (var r in restaurants)
        {
            if (DemoImageCatalog.TryGetVenueImage(r.Name, out var demoVenueUrl) &&
                ShouldAssignDemoImage(r.LogoUrl, webRoot))
            {
                if (!string.Equals(r.LogoUrl, demoVenueUrl, StringComparison.OrdinalIgnoreCase))
                {
                    r.LogoUrl = demoVenueUrl;
                    changed = true;
                }
            }

            foreach (var item in r.MenuItems)
            {
                if (DemoImageCatalog.TryGetMenuItemImage(item.Name, out var demoItemUrl) &&
                    ShouldAssignDemoImage(item.ImageUrl, webRoot))
                {
                    if (!string.Equals(item.ImageUrl, demoItemUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        item.ImageUrl = demoItemUrl;
                        changed = true;
                    }
                }
            }
        }

        if (changed)
        {
            db.SaveChanges();
        }
    }

    private static bool ShouldAssignDemoImage(string? currentUrl, string? webRoot)
    {
        if (string.IsNullOrWhiteSpace(currentUrl))
            return true;

        var trimmed = currentUrl.Trim();
        if (LegacyTestUploadFileNames.Any(legacy =>
                trimmed.EndsWith("/" + legacy, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (trimmed.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(webRoot))
        {
            var rel = trimmed.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.Combine(webRoot, rel);
            if (!File.Exists(fullPath))
                return true;
        }

        return false;
    }

    private static List<Restaurant> BuildCairoDemoVenues() => new()
    {
        // ============================================================
        // Dataset 1: Gezira Sporting Club Cairo Venues (8 Venues, 80 Items)
        // ============================================================
        new()
        {
            Name = "Nile Grill & Mashawi",
            Category = "Restaurant",
            ClubZone = "Golf Lawn Terrace",
            Description = "Authentic Egyptian charcoal-grilled meats, mezzeh platters, and wood-fired baladi bread overlooking the Gezira golf greens.",
            OpeningHours = "12:00 PM - 12:00 AM",
            AvgPrepMinutes = 25,
            CommissionRatePercent = 12.0m,
            AccentColor = "#8B2635",
            IsFeatured = true,
            DisplayOrder = 1,
            OdooPartnerId = 2001,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Mixed Grill Platter", CategoryName = "Grills", Description = "Charcoal-grilled kofta, shish tawook, and lamb chops served with grilled tomatoes, tahini, and warm baladi bread.", PriceEGP = 480.00m, PrepMinutes = 25, IsPopular = true },
                new() { Name = "Charcoal Veal Kofta", CategoryName = "Grills", Description = "Spiced minced veal skewers grilled over oak charcoal with parsley, onions, and sesame tahini.", PriceEGP = 320.00m, PrepMinutes = 20, IsPopular = true },
                new() { Name = "Lamb Chops (Riyash)", CategoryName = "Grills", Description = "Marinated tender Egyptian lamb chops char-grilled to order with roasted baby potatoes.", PriceEGP = 540.00m, PrepMinutes = 25, IsPopular = true },
                new() { Name = "Shish Tawook Platter", CategoryName = "Grills", Description = "Yogurt-and-garlic marinated chicken breast skewers with pickled turnips, toumeya, and vermicelli rice.", PriceEGP = 295.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Hawawshi Baladi", CategoryName = "Egyptian Classics", Description = "Crispy baladi flatbread stuffed with spiced minced beef, green chili, and caramelized onions.", PriceEGP = 195.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Grilled Ribeye Steak", CategoryName = "Grills", Description = "300g prime beef ribeye with rosemary butter, sauteed seasonal vegetables, and mashed potatoes.", PriceEGP = 620.00m, PrepMinutes = 25, IsPopular = false },
                new() { Name = "Molokhia with Half Chicken", CategoryName = "Egyptian Classics", Description = "Traditional garlic-coriander molokhia stew served with oven-roasted half chicken and white rice.", PriceEGP = 310.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Oriental Mezzeh Platter", CategoryName = "Appetizers", Description = "Hummus, baba ghanoush, stuffed vine leaves, and sesame tahini served with toasted pita.", PriceEGP = 185.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Fattoush & Pomegranate Salad", CategoryName = "Salads", Description = "Crisp romaine, radish, cucumber, toasted pita chips, and tangy pomegranate molasses dressing.", PriceEGP = 135.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Om Ali with Roasted Nuts", CategoryName = "Desserts", Description = "Baked puff pastry soaked in warm sweetened milk, topped with clotted cream, raisins, and pistachios.", PriceEGP = 145.00m, PrepMinutes = 12, IsPopular = true }
            }
        },
        new()
        {
            Name = "Zamalek Trattoria",
            Category = "Restaurant",
            ClubZone = "Main Clubhouse Patio",
            Description = "Artisanal wood-fired Neapolitan pizzas, handmade pasta, and fresh Mediterranean salads in a sunlit Zamalek courtyard setting.",
            OpeningHours = "12:00 PM - 11:30 PM",
            AvgPrepMinutes = 20,
            CommissionRatePercent = 12.0m,
            AccentColor = "#2D6A4F",
            IsFeatured = true,
            DisplayOrder = 2,
            OdooPartnerId = 2002,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Margherita DOP Pizza", CategoryName = "Wood-Fired Pizza", Description = "San Marzano tomato sauce, fior di latte mozzarella, fresh sweet basil, and extra-virgin olive oil.", PriceEGP = 245.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Truffle & Wild Mushroom Pizza", CategoryName = "Wood-Fired Pizza", Description = "White cream base, roasted portobello and oyster mushrooms, mozzarella, and black truffle oil.", PriceEGP = 335.00m, PrepMinutes = 16, IsPopular = true },
                new() { Name = "Pepperoni & Hot Honey Pizza", CategoryName = "Wood-Fired Pizza", Description = "Crispy beef pepperoni, aged mozzarella, oregano, and a drizzle of chili-infused Cairo honey.", PriceEGP = 310.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Chicken Alfredo Fettuccine", CategoryName = "Pasta", Description = "Fresh egg fettuccine tossed in aged Parmesan cream sauce with herb-grilled chicken breast.", PriceEGP = 295.00m, PrepMinutes = 18, IsPopular = true },
                new() { Name = "Beef Lasagna al Forno", CategoryName = "Pasta", Description = "Slow-simmered beef bolognese layered with fresh pasta sheets, creamy bechamel, and mozzarella.", PriceEGP = 320.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Penne Arrabbiata", CategoryName = "Pasta", Description = "Al dente penne in spicy garlic-and-chili San Marzano tomato sauce finished with fresh parsley.", PriceEGP = 215.00m, PrepMinutes = 15, IsPopular = false },
                new() { Name = "Grilled Salmon Risotto", CategoryName = "Mains", Description = "Creamy saffron Arborio risotto topped with pan-seared Norwegian salmon and lemon zest.", PriceEGP = 495.00m, PrepMinutes = 22, IsPopular = false },
                new() { Name = "Burrata & Heirloom Tomato Salad", CategoryName = "Salads", Description = "Creamy Italian burrata over ripe tomatoes, wild arugula, roasted pine nuts, and balsamic glaze.", PriceEGP = 265.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Garlic Parmesan Focaccia", CategoryName = "Appetizers", Description = "Warm rosemary sea-salt focaccia brushed with roasted garlic oil and shaved Parmigiano.", PriceEGP = 120.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Classic Tiramisu", CategoryName = "Desserts", Description = "Espresso-soaked savoiardi biscuits layered with whipped mascarpone cream and Dutch cocoa.", PriceEGP = 165.00m, PrepMinutes = 8, IsPopular = true }
            }
        },
        new()
        {
            Name = "El Gezira Seafood Pavilion",
            Category = "Restaurant",
            ClubZone = "Nile Side Pavilion",
            Description = "Alexandrian-style fresh seafood, jumbo grilled shrimp, sea bass singari, and rich coastal bisque served fresh daily.",
            OpeningHours = "1:00 PM - 11:30 PM",
            AvgPrepMinutes = 28,
            CommissionRatePercent = 14.0m,
            AccentColor = "#1D3557",
            IsFeatured = true,
            DisplayOrder = 3,
            OdooPartnerId = 2003,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Grilled Sea Bass Singari", CategoryName = "Main Seafood", Description = "Whole butterflied sea bass baked with Alexandrian herbs, bell peppers, lemon, and cumin.", PriceEGP = 490.00m, PrepMinutes = 28, IsPopular = true },
                new() { Name = "Butterfly Garlic Butter Shrimp", CategoryName = "Main Seafood", Description = "Jumbo Red Sea shrimp char-grilled with lemon-garlic herb butter and served over sayadeya rice.", PriceEGP = 560.00m, PrepMinutes = 22, IsPopular = true },
                new() { Name = "Crispy Fried Calamari", CategoryName = "Appetizers", Description = "Lightly dusted golden calamari rings served with homemade tartar sauce and lemon wedges.", PriceEGP = 265.00m, PrepMinutes = 14, IsPopular = true },
                new() { Name = "Alexandrian Seafood Soup", CategoryName = "Soups", Description = "Rich creamy coastal bisque loaded with shrimp, calamari, white fish fillet, and fresh dill.", PriceEGP = 210.00m, PrepMinutes = 12, IsPopular = true },
                new() { Name = "Sayadeya Fish & Spiced Rice", CategoryName = "Main Seafood", Description = "Pan-seared white fish fillet over caramelized-onion sayadeya rice with toasted almonds.", PriceEGP = 360.00m, PrepMinutes = 22, IsPopular = false },
                new() { Name = "Mixed Seafood Clay Tagine", CategoryName = "Tagines", Description = "Oven-baked clay pot with shrimp, squid, fish fillet, and spiced tomato-coriander sauce.", PriceEGP = 470.00m, PrepMinutes = 26, IsPopular = false },
                new() { Name = "Grilled Salmon Fillet", CategoryName = "Main Seafood", Description = "220g grilled salmon fillet with dill-caper sauce, steamed broccoli, and herb rice.", PriceEGP = 520.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Smoked Herring (Renga) Salad", CategoryName = "Appetizers", Description = "Traditional Egyptian smoked herring tossed with tahini, diced tomatoes, green onion, and lemon.", PriceEGP = 175.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Tahini & Pickled Eggplant Trio", CategoryName = "Salads", Description = "Velvety sesame tahini, garlicky pickled baby eggplant, and chopped baladi tomato salad.", PriceEGP = 125.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Crispy Kunafa with Cream", CategoryName = "Desserts", Description = "Golden shredded phyllo pastry filled with fresh Egyptian qishta and light orange-blossom syrup.", PriceEGP = 155.00m, PrepMinutes = 12, IsPopular = true }
            }
        },
        new()
        {
            Name = "Cairo Smash & Burger Co.",
            Category = "Restaurant",
            ClubZone = "Poolside Deck",
            Description = "Double-smashed Angus beef burgers, crispy buttermilk chicken sandwiches, loaded truffle fries, and poolside comfort classics.",
            OpeningHours = "11:00 AM - 12:00 AM",
            AvgPrepMinutes = 15,
            CommissionRatePercent = 10.0m,
            AccentColor = "#D97706",
            IsFeatured = false,
            DisplayOrder = 4,
            OdooPartnerId = 2004,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Classic Double Smash Burger", CategoryName = "Burgers", Description = "Two smashed Angus beef patties, melted American cheddar, caramelized onions, pickles, and house sauce on brioche.", PriceEGP = 265.00m, PrepMinutes = 14, IsPopular = true },
                new() { Name = "Truffle Swiss Mushroom Burger", CategoryName = "Burgers", Description = "Double Angus smash patties topped with sauteed button mushrooms, melted Swiss cheese, and truffle aioli.", PriceEGP = 305.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Spicy Jalapeno Crunch Burger", CategoryName = "Burgers", Description = "Smashed beef patty, pepper jack cheese, crispy onion straws, pickled jalapenos, and chipotle mayo.", PriceEGP = 280.00m, PrepMinutes = 14, IsPopular = false },
                new() { Name = "Crispy Buttermilk Chicken Burger", CategoryName = "Chicken", Description = "Crunchy spiced chicken thigh, tangy cabbage slaw, dill pickles, and honey-mustard glaze on toasted brioche.", PriceEGP = 245.00m, PrepMinutes = 14, IsPopular = true },
                new() { Name = "Smoked Brisket Philly Sandwich", CategoryName = "Sandwiches", Description = "Slow-smoked sliced beef brisket with sauteed peppers, onions, and warm provolone cheese sauce.", PriceEGP = 325.00m, PrepMinutes = 16, IsPopular = false },
                new() { Name = "Loaded Cheese & Beef Fries", CategoryName = "Sides", Description = "Crispy skin-on fries topped with cheddar cheese sauce, seasoned beef bits, and jalapenos.", PriceEGP = 175.00m, PrepMinutes = 10, IsPopular = true },
                new() { Name = "Truffle Parmesan Fries", CategoryName = "Sides", Description = "Golden shoestring fries tossed in white truffle oil, grated Parmesan, and chopped parsley.", PriceEGP = 135.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Buffalo Chicken Wings (8 pcs)", CategoryName = "Appetizers", Description = "Crispy chicken wings glazed in tangy buffalo sauce served with celery sticks and ranch dip.", PriceEGP = 235.00m, PrepMinutes = 15, IsPopular = false },
                new() { Name = "Grilled Chicken Caesar Salad", CategoryName = "Salads", Description = "Crisp romaine lettuce, grilled chicken breast, herb croutons, shaved Parmesan, and Caesar dressing.", PriceEGP = 215.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Warm Chocolate Brownie Sundae", CategoryName = "Desserts", Description = "Fudgy dark chocolate brownie topped with vanilla bean ice cream and hot fudge drizzle.", PriceEGP = 160.00m, PrepMinutes = 10, IsPopular = true }
            }
        },
        new()
        {
            Name = "Qahwa & Croissant Zamalek",
            Category = "Cafe",
            ClubZone = "Tennis Courts Lounge",
            Description = "Specialty single-origin espresso bar, freshly baked French butter croissants, and morning breakfast plates for early clubgoers.",
            OpeningHours = "7:00 AM - 11:00 PM",
            AvgPrepMinutes = 8,
            CommissionRatePercent = 10.0m,
            AccentColor = "#6F4E37",
            IsFeatured = true,
            DisplayOrder = 5,
            OdooPartnerId = 2005,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Spanish Latte (Iced or Hot)", CategoryName = "Specialty Coffee", Description = "Double shot of house espresso blended with velvety steamed or chilled milk and condensed milk.", PriceEGP = 115.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Flat White", CategoryName = "Specialty Coffee", Description = "Rich double ristretto topped with silky micro-foamed milk.", PriceEGP = 95.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Double Espresso", CategoryName = "Specialty Coffee", Description = "Freshly pulled double shot of medium-roast Ethiopian and Brazilian specialty beans.", PriceEGP = 70.00m, PrepMinutes = 3, IsPopular = false },
                new() { Name = "Caramel Macchiato", CategoryName = "Specialty Coffee", Description = "Espresso poured over vanilla milk and finished with house-made salted caramel drizzle.", PriceEGP = 115.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Ceremonial Matcha Latte", CategoryName = "Tea & Matcha", Description = "Stone-ground Japanese green tea whisked with steamed milk or iced oat milk.", PriceEGP = 130.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Classic French Butter Croissant", CategoryName = "Bakery", Description = "Flaky, golden laminated croissant baked fresh every morning with Normandy butter.", PriceEGP = 85.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Pistachio Filled Croissant", CategoryName = "Bakery", Description = "Crisp butter croissant generously piped with roasted Sicilian pistachio cream.", PriceEGP = 135.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Smoked Turkey & Gruyere Croissant", CategoryName = "Breakfast", Description = "Warm butter croissant filled with smoked turkey breast, melted Gruyere, and Dijon mustard.", PriceEGP = 165.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Avocado Sourdough Toast", CategoryName = "Breakfast", Description = "Toasted country sourdough topped with smashed avocado, poached egg, chili flakes, and microgreens.", PriceEGP = 185.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "San Sebastian Burnt Cheesecake", CategoryName = "Desserts", Description = "Creamy caramelized Basque cheesecake served with warm Belgian milk chocolate sauce.", PriceEGP = 175.00m, PrepMinutes = 5, IsPopular = true }
            }
        },
        new()
        {
            Name = "Lotus Garden Tea & Cafe",
            Category = "Cafe",
            ClubZone = "Croquet Lawn Garden",
            Description = "Tranquil outdoor garden cafe offering Egyptian hibiscus, Moroccan mint tea, specialty Turkish coffee, and afternoon pastries.",
            OpeningHours = "8:00 AM - 11:30 PM",
            AvgPrepMinutes = 10,
            CommissionRatePercent = 10.0m,
            AccentColor = "#4A7C59",
            IsFeatured = true,
            DisplayOrder = 6,
            OdooPartnerId = 2006,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Cardamom Turkish Coffee", CategoryName = "Hot Beverages", Description = "Finely ground dark-roast Arabic coffee brewed slowly in a copper kanaka with green cardamom.", PriceEGP = 65.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Moroccan Fresh Mint Tea Pot", CategoryName = "Tea", Description = "Steeped gunpowder green tea infused with fresh garden mint leaves, serves two.", PriceEGP = 110.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Iced Karkadeh Cooler", CategoryName = "Cold Beverages", Description = "Chilled Aswan hibiscus flower infusion lightly sweetened with a splash of fresh lime.", PriceEGP = 75.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Classic Sahlab with Nuts", CategoryName = "Hot Beverages", Description = "Warm velvety orchid-root milk drink topped with cinnamon, coconut flakes, raisins, and roasted nuts.", PriceEGP = 95.00m, PrepMinutes = 7, IsPopular = true },
                new() { Name = "English Breakfast Tea Pot", CategoryName = "Tea", Description = "Full-bodied Assam and Ceylon loose-leaf black tea served with fresh milk and lemon slices.", PriceEGP = 95.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Cinnamon Apple Crumble Tart", CategoryName = "Pastries", Description = "Warm spiced Egyptian apple filling under a buttery oat streusel crust.", PriceEGP = 130.00m, PrepMinutes = 6, IsPopular = false },
                new() { Name = "Egyptian Basbousa with Qishta", CategoryName = "Desserts", Description = "Semolina honey cake topped with fresh farm clotted cream and crushed hazelnuts.", PriceEGP = 115.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Grilled Halloumi & Pesto Panini", CategoryName = "Light Bites", Description = "Pressed ciabatta with grilled Cyprus halloumi, basil pesto, sun-dried tomatoes, and rocket.", PriceEGP = 175.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Fresh Orange & Carrot Juice", CategoryName = "Fresh Juices", Description = "100% freshly pressed seasonal Egyptian oranges and sweet carrots with a hint of ginger.", PriceEGP = 90.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "English Scones with Clotted Cream", CategoryName = "Pastries", Description = "Two warm buttermilk scones served with strawberry preserve and fresh clotted cream.", PriceEGP = 140.00m, PrepMinutes = 7, IsPopular = false }
            }
        },
        new()
        {
            Name = "Nile Breeze Juice & Acai Bar",
            Category = "Cafe",
            ClubZone = "Olympic Pool & Gym",
            Description = "Cold-pressed Cairo fruit juices, antioxidant acai bowls, protein smoothies, and light post-workout bites next to the gym.",
            OpeningHours = "7:00 AM - 10:00 PM",
            AvgPrepMinutes = 7,
            CommissionRatePercent = 8.0m,
            AccentColor = "#0F766E",
            IsFeatured = false,
            DisplayOrder = 7,
            OdooPartnerId = 2007,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Classic Brazilian Acai Bowl", CategoryName = "Bowls", Description = "Organic blended acai topped with crunchy honey granola, sliced banana, strawberries, and chia seeds.", PriceEGP = 215.00m, PrepMinutes = 7, IsPopular = true },
                new() { Name = "Ismailia Mango & Passionfruit Smoothie", CategoryName = "Smoothies", Description = "Thick tropical blend of ripe Egyptian mango, passionfruit puree, and Greek yogurt.", PriceEGP = 120.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Peanut Butter Chocolate Protein Shake", CategoryName = "Protein Shakes", Description = "30g whey protein blended with natural peanut butter, banana, cocoa, and almond milk.", PriceEGP = 155.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Green Detox Cold-Pressed Juice", CategoryName = "Cold-Pressed", Description = "Freshly cold-pressed cucumber, green apple, celery, baby spinach, and lemon.", PriceEGP = 105.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Sugarcane & Fresh Lemon Cooler", CategoryName = "Fresh Juices", Description = "Chilled Upper Egypt sugarcane juice pressed fresh with zesty baladi lime.", PriceEGP = 75.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Iced Matcha Coconut Water", CategoryName = "Refreshers", Description = "Hydrating chilled coconut water layered with whisked ceremonial green matcha.", PriceEGP = 135.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Greek Yogurt Berry Parfait", CategoryName = "Bowls", Description = "Strained Greek yogurt layered with mixed berries, toasted almonds, and raw wildflower honey.", PriceEGP = 145.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Grilled Chicken Quinoa Wrap", CategoryName = "Healthy Bites", Description = "Whole-wheat tortilla packed with herb chicken breast, tri-color quinoa, avocado, and light yogurt dressing.", PriceEGP = 195.00m, PrepMinutes = 9, IsPopular = true },
                new() { Name = "Oat & Dark Chocolate Energy Bites", CategoryName = "Snacks", Description = "Four no-bake energy balls made with rolled oats, Medjool dates, peanut butter, and 70% dark chocolate.", PriceEGP = 95.00m, PrepMinutes = 3, IsPopular = false },
                new() { Name = "Fresh Seasonal Fruit Platter", CategoryName = "Bowls", Description = "Chilled assortment of watermelon, cantaloupe, mango, pineapple, and red grapes.", PriceEGP = 150.00m, PrepMinutes = 6, IsPopular = false }
            }
        },
        new()
        {
            Name = "Khedivial Coffee House",
            Category = "Cafe",
            ClubZone = "Equestrian & Heritage Veranda",
            Description = "Classic Cairo club veranda serving traditional coffeehouse brews, iced mocha, artisanal waffles, and late-night desserts.",
            OpeningHours = "8:00 AM - 12:30 AM",
            AvgPrepMinutes = 10,
            CommissionRatePercent = 10.0m,
            AccentColor = "#7C2D12",
            IsFeatured = false,
            DisplayOrder = 8,
            OdooPartnerId = 2008,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Hazelnut Turkish Coffee", CategoryName = "Hot Beverages", Description = "Creamy hazelnut-infused Turkish coffee brewed to order with rich foam.", PriceEGP = 75.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Iced White Chocolate Mocha", CategoryName = "Iced Coffee", Description = "Double espresso swirled with white chocolate sauce, cold milk, and light whipped cream.", PriceEGP = 125.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Classic Cappuccino", CategoryName = "Hot Beverages", Description = "Balanced espresso with steamed milk and thick velvety foam dusted with cocoa.", PriceEGP = 95.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Cold Brew Citrus Tonic", CategoryName = "Iced Coffee", Description = "18-hour slow-steeped cold brew coffee over tonic water with a fresh orange peel twist.", PriceEGP = 115.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Fresh Lemon Mint Frappe", CategoryName = "Cold Beverages", Description = "Crushed-ice blend of fresh Egyptian lime juice and aromatic garden mint leaves.", PriceEGP = 85.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Belgian Lotus Biscoff Waffle", CategoryName = "Desserts", Description = "Crisp golden Belgian waffle drizzled with warm Lotus Biscoff spread and crushed biscuits.", PriceEGP = 165.00m, PrepMinutes = 10, IsPopular = true },
                new() { Name = "Nutella & Strawberry Crepe", CategoryName = "Desserts", Description = "Thin French-style crepe folded with warm Nutella hazelnut spread and fresh sliced strawberries.", PriceEGP = 160.00m, PrepMinutes = 9, IsPopular = true },
                new() { Name = "Pistachio Baklava Plate", CategoryName = "Desserts", Description = "Assortment of four crisp phyllo pastries layered with roasted green pistachios and light syrup.", PriceEGP = 140.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Smoked Salmon Cream Cheese Bagel", CategoryName = "Light Bites", Description = "Toasted sesame bagel layered with dill cream cheese, smoked salmon, capers, and red onion.", PriceEGP = 225.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Warm Date Cake with Caramel", CategoryName = "Desserts", Description = "Moist Egyptian date sponge cake drenched in warm toffee sauce with a scoop of vanilla ice cream.", PriceEGP = 155.00m, PrepMinutes = 8, IsPopular = false }
            }
        },

        // ============================================================
        // Dataset 2: Bilingual Club Venues from Spreadsheet (8 Venues, 80 Items)
        // ============================================================
        new()
        {
            Name = "Nile Garden Grill",
            Category = "Restaurant",
            ClubZone = "Nile Garden",
            Description = "Egyptian Grill — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "12:00 PM - 11:00 PM",
            AvgPrepMinutes = 20,
            CommissionRatePercent = 10.0m,
            AccentColor = "#991B1B",
            IsFeatured = false,
            DisplayOrder = 9,
            OdooPartnerId = 2009,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Lentil Soup", CategoryName = "Starter", Description = "شوربة عدس", PriceEGP = 85.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Hummus", CategoryName = "Starter", Description = "حمص", PriceEGP = 90.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Baba Ghanoush", CategoryName = "Starter", Description = "بابا غنوج", PriceEGP = 90.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Kofta Platter", CategoryName = "Main", Description = "طبق كفتة", PriceEGP = 260.00m, PrepMinutes = 20, IsPopular = true },
                new() { Name = "Shish Tawook", CategoryName = "Main", Description = "شيش طاووق", PriceEGP = 240.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Mixed Grill", CategoryName = "Main", Description = "مشويات مشكلة", PriceEGP = 420.00m, PrepMinutes = 25, IsPopular = true },
                new() { Name = "Grilled Lamb Chops", CategoryName = "Main", Description = "ريش ضاني", PriceEGP = 480.00m, PrepMinutes = 25, IsPopular = true },
                new() { Name = "Rice with Vermicelli", CategoryName = "Side", Description = "أرز بالشعرية", PriceEGP = 60.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Om Ali", CategoryName = "Dessert", Description = "أم علي", PriceEGP = 110.00m, PrepMinutes = 12, IsPopular = true },
                new() { Name = "Lemon Mint", CategoryName = "Drink", Description = "ليمون نعناع", PriceEGP = 70.00m, PrepMinutes = 5, IsPopular = false }
            }
        },
        new()
        {
            Name = "Lido Italian Kitchen",
            Category = "Restaurant",
            ClubZone = "Lido Poolside",
            Description = "Italian — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "12:00 PM - 11:00 PM",
            AvgPrepMinutes = 18,
            CommissionRatePercent = 10.0m,
            AccentColor = "#166534",
            IsFeatured = false,
            DisplayOrder = 10,
            OdooPartnerId = 2010,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Bruschetta", CategoryName = "Starter", Description = "بروسكيتا", PriceEGP = 110.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Caesar Salad", CategoryName = "Starter", Description = "سلطة سيزر", PriceEGP = 150.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Mushroom Soup", CategoryName = "Starter", Description = "شوربة مشروم", PriceEGP = 120.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Margherita Pizza", CategoryName = "Main", Description = "بيتزا مارجريتا", PriceEGP = 180.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Pepperoni Pizza", CategoryName = "Main", Description = "بيتزا بيبروني", PriceEGP = 230.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Penne Arrabbiata", CategoryName = "Main", Description = "بيني أرابياتا", PriceEGP = 160.00m, PrepMinutes = 15, IsPopular = false },
                new() { Name = "Fettuccine Alfredo", CategoryName = "Main", Description = "فيتوتشيني ألفريدو", PriceEGP = 220.00m, PrepMinutes = 18, IsPopular = true },
                new() { Name = "Chicken Parmesan", CategoryName = "Main", Description = "دجاج بارميزان", PriceEGP = 270.00m, PrepMinutes = 20, IsPopular = false },
                new() { Name = "Tiramisu", CategoryName = "Dessert", Description = "تيراميسو", PriceEGP = 140.00m, PrepMinutes = 8, IsPopular = true },
                new() { Name = "Fresh Orange Juice", CategoryName = "Drink", Description = "عصير برتقال", PriceEGP = 75.00m, PrepMinutes = 5, IsPopular = false }
            }
        },
        new()
        {
            Name = "Clubhouse Burger",
            Category = "Restaurant",
            ClubZone = "Main Clubhouse",
            Description = "American — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "11:00 AM - 11:00 PM",
            AvgPrepMinutes = 15,
            CommissionRatePercent = 10.0m,
            AccentColor = "#B45309",
            IsFeatured = false,
            DisplayOrder = 11,
            OdooPartnerId = 2011,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "French Fries", CategoryName = "Starter", Description = "بطاطس محمرة", PriceEGP = 65.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Onion Rings", CategoryName = "Starter", Description = "حلقات بصل", PriceEGP = 80.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Chicken Wings", CategoryName = "Starter", Description = "أجنحة دجاج", PriceEGP = 140.00m, PrepMinutes = 12, IsPopular = true },
                new() { Name = "Classic Beef Burger", CategoryName = "Main", Description = "برجر لحم كلاسيك", PriceEGP = 190.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Cheese Burger", CategoryName = "Main", Description = "تشيز برجر", PriceEGP = 210.00m, PrepMinutes = 15, IsPopular = true },
                new() { Name = "Mushroom Burger", CategoryName = "Main", Description = "برجر مشروم", PriceEGP = 230.00m, PrepMinutes = 15, IsPopular = false },
                new() { Name = "Crispy Chicken Sandwich", CategoryName = "Main", Description = "ساندوتش دجاج كرسبي", PriceEGP = 170.00m, PrepMinutes = 12, IsPopular = false },
                new() { Name = "Club Sandwich", CategoryName = "Main", Description = "كلوب ساندوتش", PriceEGP = 180.00m, PrepMinutes = 12, IsPopular = true },
                new() { Name = "Brownie with Ice Cream", CategoryName = "Dessert", Description = "براوني بالآيس كريم", PriceEGP = 120.00m, PrepMinutes = 8, IsPopular = false },
                new() { Name = "Soft Drink", CategoryName = "Drink", Description = "مشروب غازي", PriceEGP = 35.00m, PrepMinutes = 3, IsPopular = false }
            }
        },
        new()
        {
            Name = "Koshary El Nady",
            Category = "Restaurant",
            ClubZone = "Club Food Court",
            Description = "Egyptian — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "10:00 AM - 10:00 PM",
            AvgPrepMinutes = 10,
            CommissionRatePercent = 8.0m,
            AccentColor = "#9A3412",
            IsFeatured = true,
            DisplayOrder = 12,
            OdooPartnerId = 2012,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Small Koshary", CategoryName = "Main", Description = "كشري صغير", PriceEGP = 45.00m, PrepMinutes = 8, IsPopular = true },
                new() { Name = "Large Koshary", CategoryName = "Main", Description = "كشري كبير", PriceEGP = 70.00m, PrepMinutes = 8, IsPopular = true },
                new() { Name = "Macarona Bechamel", CategoryName = "Main", Description = "مكرونة بشاميل", PriceEGP = 110.00m, PrepMinutes = 12, IsPopular = true },
                new() { Name = "Alexandrian Liver Sandwich", CategoryName = "Main", Description = "ساندوتش كبدة إسكندراني", PriceEGP = 55.00m, PrepMinutes = 10, IsPopular = true },
                new() { Name = "Sausage Sandwich", CategoryName = "Main", Description = "ساندوتش سجق", PriceEGP = 60.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Extra Daqqa", CategoryName = "Side", Description = "دقة إضافية", PriceEGP = 10.00m, PrepMinutes = 2, IsPopular = false },
                new() { Name = "Tahini Salad", CategoryName = "Side", Description = "سلطة طحينة", PriceEGP = 30.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Rice Pudding", CategoryName = "Dessert", Description = "أرز باللبن", PriceEGP = 45.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Mahalabia", CategoryName = "Dessert", Description = "مهلبية", PriceEGP = 40.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Tamarind Juice", CategoryName = "Drink", Description = "تمر هندي", PriceEGP = 30.00m, PrepMinutes = 3, IsPopular = false }
            }
        },
        new()
        {
            Name = "Lotus Cafe",
            Category = "Cafe",
            ClubZone = "Lotus Garden",
            Description = "Coffee House — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "08:00 AM - 11:00 PM",
            AvgPrepMinutes = 8,
            CommissionRatePercent = 10.0m,
            AccentColor = "#5C4033",
            IsFeatured = false,
            DisplayOrder = 13,
            OdooPartnerId = 2013,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Espresso", CategoryName = "Hot Drink", Description = "إسبريسو", PriceEGP = 60.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Cappuccino", CategoryName = "Hot Drink", Description = "كابتشينو", PriceEGP = 90.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Cafe Latte", CategoryName = "Hot Drink", Description = "لاتيه", PriceEGP = 95.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Turkish Coffee", CategoryName = "Hot Drink", Description = "قهوة تركي", PriceEGP = 50.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Mint Tea", CategoryName = "Hot Drink", Description = "شاي بالنعناع", PriceEGP = 40.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Iced Latte", CategoryName = "Cold Drink", Description = "آيس لاتيه", PriceEGP = 105.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Mango Juice", CategoryName = "Cold Drink", Description = "عصير مانجو", PriceEGP = 85.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Butter Croissant", CategoryName = "Bakery", Description = "كرواسون زبدة", PriceEGP = 65.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Cheesecake", CategoryName = "Dessert", Description = "تشيز كيك", PriceEGP = 130.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Turkey Sandwich", CategoryName = "Food", Description = "ساندوتش تركي", PriceEGP = 140.00m, PrepMinutes = 8, IsPopular = false }
            }
        },
        new()
        {
            Name = "Tennis Court Cafe",
            Category = "Cafe",
            ClubZone = "Tennis Courts",
            Description = "Healthy — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "07:00 AM - 10:00 PM",
            AvgPrepMinutes = 8,
            CommissionRatePercent = 8.0m,
            AccentColor = "#15803D",
            IsFeatured = false,
            DisplayOrder = 14,
            OdooPartnerId = 2014,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Americano", CategoryName = "Hot Drink", Description = "أمريكانو", PriceEGP = 75.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Flat White", CategoryName = "Hot Drink", Description = "فلات وايت", PriceEGP = 95.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Hot Chocolate", CategoryName = "Hot Drink", Description = "هوت شوكليت", PriceEGP = 90.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Strawberry Smoothie", CategoryName = "Cold Drink", Description = "سموذي فراولة", PriceEGP = 100.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Banana Milkshake", CategoryName = "Cold Drink", Description = "ميلك شيك موز", PriceEGP = 105.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Mineral Water", CategoryName = "Cold Drink", Description = "مياه معدنية", PriceEGP = 20.00m, PrepMinutes = 2, IsPopular = false },
                new() { Name = "Granola Yogurt Bowl", CategoryName = "Food", Description = "زبادي بالجرانولا", PriceEGP = 120.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Grilled Halloumi Sandwich", CategoryName = "Food", Description = "ساندوتش حلومي", PriceEGP = 130.00m, PrepMinutes = 10, IsPopular = true },
                new() { Name = "Chicken Caesar Wrap", CategoryName = "Food", Description = "راب دجاج سيزر", PriceEGP = 160.00m, PrepMinutes = 10, IsPopular = false },
                new() { Name = "Blueberry Muffin", CategoryName = "Bakery", Description = "مافن توت", PriceEGP = 70.00m, PrepMinutes = 4, IsPopular = false }
            }
        },
        new()
        {
            Name = "Palm Terrace",
            Category = "Cafe",
            ClubZone = "Palm Terrace",
            Description = "Oriental — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "09:00 AM - 12:00 AM",
            AvgPrepMinutes = 10,
            CommissionRatePercent = 10.0m,
            AccentColor = "#0E7490",
            IsFeatured = false,
            DisplayOrder = 15,
            OdooPartnerId = 2015,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "Sahlab", CategoryName = "Hot Drink", Description = "سحلب", PriceEGP = 70.00m, PrepMinutes = 7, IsPopular = true },
                new() { Name = "Hibiscus Tea", CategoryName = "Hot Drink", Description = "كركديه ساخن", PriceEGP = 45.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Anise Tea", CategoryName = "Hot Drink", Description = "ينسون", PriceEGP = 40.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Sugarcane Juice", CategoryName = "Cold Drink", Description = "عصير قصب", PriceEGP = 35.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Guava Juice", CategoryName = "Cold Drink", Description = "عصير جوافة", PriceEGP = 70.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Iced Hibiscus", CategoryName = "Cold Drink", Description = "كركديه مثلج", PriceEGP = 55.00m, PrepMinutes = 4, IsPopular = true },
                new() { Name = "Basbousa", CategoryName = "Dessert", Description = "بسبوسة", PriceEGP = 60.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Konafa with Cream", CategoryName = "Dessert", Description = "كنافة بالقشطة", PriceEGP = 95.00m, PrepMinutes = 8, IsPopular = true },
                new() { Name = "Fruit Salad", CategoryName = "Dessert", Description = "سلطة فواكه", PriceEGP = 90.00m, PrepMinutes = 6, IsPopular = false },
                new() { Name = "Feteer with Honey", CategoryName = "Food", Description = "فطير بالعسل", PriceEGP = 130.00m, PrepMinutes = 12, IsPopular = true }
            }
        },
        new()
        {
            Name = "Croquet Corner",
            Category = "Cafe",
            ClubZone = "Croquet Lawn",
            Description = "Coffee and Desserts — Gezira Sporting Club, Zamalek, Cairo.",
            OpeningHours = "08:00 AM - 11:00 PM",
            AvgPrepMinutes = 8,
            CommissionRatePercent = 10.0m,
            AccentColor = "#6B21A8",
            IsFeatured = false,
            DisplayOrder = 16,
            OdooPartnerId = 2016,
            MenuItems = new List<MenuItem>
            {
                new() { Name = "French Coffee", CategoryName = "Hot Drink", Description = "قهوة فرنساوي", PriceEGP = 65.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Mocha", CategoryName = "Hot Drink", Description = "موكا", PriceEGP = 105.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Green Tea", CategoryName = "Hot Drink", Description = "شاي أخضر", PriceEGP = 45.00m, PrepMinutes = 5, IsPopular = false },
                new() { Name = "Iced Americano", CategoryName = "Cold Drink", Description = "آيس أمريكانو", PriceEGP = 85.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Frappuccino", CategoryName = "Cold Drink", Description = "فرابتشينو", PriceEGP = 120.00m, PrepMinutes = 6, IsPopular = true },
                new() { Name = "Chocolate Croissant", CategoryName = "Bakery", Description = "كرواسون شوكولاتة", PriceEGP = 80.00m, PrepMinutes = 4, IsPopular = false },
                new() { Name = "Cinnamon Roll", CategoryName = "Bakery", Description = "سينابون رول", PriceEGP = 85.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Chocolate Cake", CategoryName = "Dessert", Description = "كيك شوكولاتة", PriceEGP = 125.00m, PrepMinutes = 5, IsPopular = true },
                new() { Name = "Waffle with Nutella", CategoryName = "Dessert", Description = "وافل نوتيلا", PriceEGP = 135.00m, PrepMinutes = 10, IsPopular = true },
                new() { Name = "Cheese Toast", CategoryName = "Food", Description = "توست جبنة", PriceEGP = 90.00m, PrepMinutes = 8, IsPopular = false }
            }
        }
    };

    private static void SeedBannerAds(AppDbContext db)
    {
        if (!db.BannerAds.Any())
        {
            db.BannerAds.AddRange(
                new BannerAd
                {
                    Title = "CIB Gezira Member Platinum Cashback",
                    SponsorName = "CIB Egypt",
                    Tagline = "Enjoy 15% instant cashback on all Gezira Club dining orders paid with CIB cards.",
                    Placement = AdPlacement.Header,
                    TargetUrl = "https://www.cibeg.com",
                    ThemeColor = "#1C5499",
                    MonthlyFeeEGP = 25000m,
                    Impressions = 1420,
                    Clicks = 118,
                    IsActive = true
                },
                new BannerAd
                {
                    Title = "GSC Summer Tennis Academy 2026",
                    SponsorName = "Gezira Sports Academy",
                    Tagline = "Junior & Adult coaching registrations now open at Courts 1-6. Limited slots.",
                    Placement = AdPlacement.Bottom,
                    TargetUrl = "https://geziraclub.com/tennis",
                    ThemeColor = "#296A3F",
                    MonthlyFeeEGP = 15000m,
                    Impressions = 980,
                    Clicks = 74,
                    IsActive = true
                }
            );
            db.SaveChanges();
        }
    }

    public const string DemoVenuePassword = "Venue@2026";

    private static readonly Dictionary<string, string> DemoVenueEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nile Grill & Mashawi"] = "nilegrill@geziraclub.com",
        ["Zamalek Trattoria"] = "zamalektrattoria@geziraclub.com",
        ["El Gezira Seafood Pavilion"] = "seafoodpavilion@geziraclub.com",
        ["Cairo Smash & Burger Co."] = "cairosmash@geziraclub.com",
        ["Qahwa & Croissant Zamalek"] = "qahwacroissant@geziraclub.com",
        ["Lotus Garden Tea & Cafe"] = "lotusgarden@geziraclub.com",
        ["Nile Breeze Juice & Acai Bar"] = "nilebreeze@geziraclub.com",
        ["Khedivial Coffee House"] = "khedivial@geziraclub.com",
        ["Nile Garden Grill"] = "nilegarden@geziraclub.com",
        ["Lido Italian Kitchen"] = "lidoitalian@geziraclub.com",
        ["Clubhouse Burger"] = "clubhouseburger@geziraclub.com",
        ["Koshary El Nady"] = "kosharyelnady@geziraclub.com",
        ["Lotus Cafe"] = "lotuscafe@geziraclub.com",
        ["Tennis Court Cafe"] = "tenniscourt@geziraclub.com",
        ["Palm Terrace"] = "palmterrace@geziraclub.com",
        ["Croquet Corner"] = "croquetcorner@geziraclub.com"
    };

    private static void SeedAccounts(
        AppDbContext db,
        IConfiguration? config,
        IPasswordHashingService hasher)
    {
        // 1. Seed hashed Club Admin account if none exists yet
        if (!db.AdminUsers.Any())
        {
            var adminEmail = config?["AdminAuth:Username"]?.Trim();
            var adminPassword = config?["AdminAuth:Password"];
            if (string.IsNullOrWhiteSpace(adminEmail))
                adminEmail = "admin@geziraclub.com";
            if (string.IsNullOrEmpty(adminPassword))
                adminPassword = "GscAdmin@2026";

            db.AdminUsers.Add(new AdminUser
            {
                Email = adminEmail,
                NormalizedEmail = adminEmail.ToUpperInvariant(),
                PasswordHash = hasher.HashPassword(adminPassword),
                Role = "ClubAdmin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            db.SaveChanges();
        }

        // 2. Seed demo venue accounts (hashed passwords) for any seeded venue missing an account
        var existingAccountVenueIds = db.VenueAccounts
            .Select(a => a.RestaurantId)
            .ToHashSet();

        var usedNormalizedEmails = db.VenueAccounts
            .Select(a => a.NormalizedEmail)
            .Concat(db.AdminUsers.Select(u => u.NormalizedEmail))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var venuesWithoutAccounts = db.Restaurants
            .Where(r => !existingAccountVenueIds.Contains(r.Id))
            .OrderBy(r => r.Id)
            .ToList();

        if (venuesWithoutAccounts.Count == 0)
            return;

        foreach (var venue in venuesWithoutAccounts)
        {
            var candidateEmail = DemoVenueEmails.TryGetValue(venue.Name, out var mapped)
                ? mapped
                : $"{SlugifyEmailPart(venue.Name)}@geziraclub.com";

            var normalized = candidateEmail.ToUpperInvariant();
            if (usedNormalizedEmails.Contains(normalized))
            {
                var localPart = candidateEmail.Split('@')[0];
                candidateEmail = $"{localPart}.{venue.Id}@geziraclub.com";
                normalized = candidateEmail.ToUpperInvariant();
            }

            usedNormalizedEmails.Add(normalized);
            db.VenueAccounts.Add(new VenueAccount
            {
                RestaurantId = venue.Id,
                Email = candidateEmail,
                NormalizedEmail = normalized,
                PasswordHash = hasher.HashPassword(DemoVenuePassword),
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        db.SaveChanges();
    }

    private static string SlugifyEmailPart(string name)
    {
        var slug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "");
        return string.IsNullOrEmpty(slug) ? "venue" : slug[..Math.Min(slug.Length, 30)];
    }

    private static void SeedVenuePaymentDetails(AppDbContext db)
    {
        var venues = db.Restaurants.OrderBy(r => r.DisplayOrder).ThenBy(r => r.Id).ToList();
        var changed = false;
        var index = 1;

        foreach (var venue in venues)
        {
            var slug = DemoVenueEmails.TryGetValue(venue.Name, out var email)
                ? email.Split('@')[0]
                : SlugifyEmailPart(venue.Name);

            if (string.IsNullOrWhiteSpace(venue.WalletNumber))
            {
                venue.WalletNumber = $"0100202{1000 + index:D4}";
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(venue.WalletAccountHolderName))
            {
                venue.WalletAccountHolderName = $"{venue.Name} (GSC)";
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(venue.InstaPayNumber))
            {
                venue.InstaPayNumber = $"0111303{2000 + index:D4}";
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(venue.InstaPayAddress))
            {
                venue.InstaPayAddress = $"{slug}@instapay";
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(venue.InstaPayAccountHolderName))
            {
                venue.InstaPayAccountHolderName = $"{venue.Name} - Gezira Club";
                changed = true;
            }

            index++;
        }

        if (changed)
            db.SaveChanges();
    }

    private static void SeedSiteSettings(AppDbContext db)
    {
        var defaults = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SiteSettingsService.KeySpecialOfferLabel] = SiteSettingsService.DefaultSpecialOfferLabel,
            [SiteSettingsService.KeyAdvertiseWithClubText] = SiteSettingsService.DefaultAdvertiseWithClubText,
            [SiteSettingsService.KeyAdvertiseWithClubSubtitle] = SiteSettingsService.DefaultAdvertiseWithClubSubtitle
        };

        var existingKeys = db.SiteSettings.Select(s => s.Key).ToHashSet(StringComparer.Ordinal);
        var added = false;
        foreach (var kv in defaults)
        {
            if (!existingKeys.Contains(kv.Key))
            {
                db.SiteSettings.Add(new SiteSetting
                {
                    Key = kv.Key,
                    Value = kv.Value,
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = "System Seed"
                });
                added = true;
            }
        }

        if (added)
            db.SaveChanges();
    }
}
