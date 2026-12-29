using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The layouts of the mall, airport, school, store, theater, seaport, zoo and theme park. A city supplies
/// six name-and-line pairs: two people, three things to look at and one hidden item, in that order.
/// </summary>
public static partial class VenueCatalog
{
    private const string Shop = "mini_shop/", Animals = "../poly_by_google/", Boats = "watercraft/", Coaster = "coaster/",
        People = "mini_characters/", Nature = "nature/";

    /// <summary>Los Angeles's eight other venues.</summary>
    private static IEnumerable<Venue> OtherLosAngeles() => new[]
    {
        Mall("los-angeles", "la_mall", "Sunset Galleria", new WorldPoint(43872, 43900), new Color("ff7ab0"), new[]
        {
            ("Vendor Lucia", "Half the shutters are still down. Mine went up first."),
            ("Shopper Dev", "I only came to walk somewhere with the lights on."),
            ("Fountain", "Coins cover the bottom. People are making wishes again."),
            ("Store Directory", "Most names are crossed out. New ones are written beside them by hand."),
            ("Toy Machine", "One turn costs a ration token. It still works."),
            ("Lost Locket", "A locket with two faces inside. Someone will miss this."),
        }),
        Airport("los-angeles", "la_airport", "Skyline Air Terminal", new WorldPoint(44256, 44150), new Color("6ab8ff"), new[]
        {
            ("Pilot Nadia", "First civilian flights in a year. I still check the sky twice."),
            ("Porter Luis", "Bags come in heavier than they leave. People carry their homes."),
            ("Flight Board", "Honolulu boarding. Kyoto delayed. Reykjavik on time."),
            ("Cargo Craft", "Relief supplies are stacked inside, waiting for a crew."),
            ("Check-in Desk", "A handwritten sign says: family members fly first."),
            ("Boarding Pass", "An unused pass dated the day the occupation began."),
        }),
        School("los-angeles", "la_school", "Arroyo Public School", new WorldPoint(43744, 44042), new Color("ffd166"), new[]
        {
            ("Teacher Grace", "We lost the building for a year, not the lessons."),
            ("Pupil Sam", "I drew the drone that used to watch us. It looks silly now."),
            ("Chalkboard", "Today: fractions, then the history of our own street."),
            ("Library Shelf", "Books hidden in homes during the occupation, now returned."),
            ("Class Computer", "Patched together from three broken ones."),
            ("Secret Note", "A folded note: meet by the gate, bring chalk."),
        }),
        Store("los-angeles", "la_store", "Corner Fresh Market", new WorldPoint(43744, 43900), new Color("7be07a"), new[]
        {
            ("Grocer Amir", "Real fruit this week. Take a moment just to smell it."),
            ("Customer June", "I keep a list so I do not buy everything at once."),
            ("Fruit Stand", "Oranges from a rooftop grove across the river."),
            ("Bread Shelf", "Baked before dawn. The labels name the bakers."),
            ("Price Board", "Prices are chalked low. Some say: pay when you can."),
            ("Old Coupon", "A coupon for a flavor nobody makes anymore."),
        }),
        Theater("los-angeles", "la_theater", "Lantern Playhouse", new WorldPoint(44128, 43900), new Color("ff5d5d"), new[]
        {
            ("Director Ines", "Tonight's play is about us. We changed the ending."),
            ("Usher Paolo", "Sit anywhere. Nobody checks tickets now."),
            ("The Stage", "Painted scenery shows the skyline before and after."),
            ("Poster Wall", "Old posters are pasted over the occupation's notices."),
            ("Spotlight", "Repaired with parts from a searchlight."),
            ("Script Page", "A crossed-out line: we will not be quiet."),
        }),
        Seaport("los-angeles", "la_seaport", "San Pedro Landing", new WorldPoint(43744, 44160), new Color("4fd8c8"), new[]
        {
            ("Captain Rosa", "The blockade is gone. The harbor smells like work again."),
            ("Docker Kenji", "Count the containers twice. Somebody is waiting for each one."),
            ("Cargo Ship", "Grain and medicine, flying the flags of three cities."),
            ("Fishing Boat", "Nets mended with cable salvaged from a drone."),
            ("Manifest Board", "Arrivals are listed again, with names instead of numbers."),
            ("Bottle Message", "A note in a bottle: we made it out. We are coming back."),
        }),
        Zoo("los-angeles", "la_zoo", "Griffith Animal Refuge", new WorldPoint(43872, 44160), new Color("a6e06a"), new[]
        {
            ("Keeper Tomas", "We hid what we could. Every one of them came home."),
            ("Visitor Mei", "My son has never seen an elephant before today."),
            ("Elephant", "She watches you as if she remembers you."),
            ("Giraffe", "Taller than the wall the occupation built."),
            ("Panda", "Taking it easy, unbothered by history."),
            ("Keeper's Badge", "A badge from the keeper who stayed when everyone left."),
        }),
        ThemePark("los-angeles", "la_themepark", "Starlight Pier Park", new WorldPoint(44128, 44160), new Color("c58bff"), new[]
        {
            ("Operator Zoe", "The wheel turns again. You can see the whole city from the top."),
            ("Kid Mateo", "I rode the coaster six times. Do not tell anyone."),
            ("Ferris Wheel", "Each car is painted by a different neighborhood."),
            ("Roller Coaster", "The first run carried the people who rebuilt it."),
            ("Food Stall", "Sweet fried dough. The line never ends."),
            ("Lucky Token", "A park token from long ago, worn smooth."),
        }),
    };

    /// <summary>A venue from its scenery, six word pairs, their places and the two people's models.</summary>
    private static Venue Make(string city, string id, VenueKind kind, string name, WorldPoint door, Vector2 room,
        Color floor, Color wall, Color accent, List<VenueProp> props, (string, string)[] words, Vector2[] at,
        string first, string second)
    {
        var spots = new VenueSpot[6];
        for (int i = 0; i < 6; i++)
        {
            SpotKind spot = i < 2 ? SpotKind.Person : i < 5 ? SpotKind.Exhibit : SpotKind.Find;
            string model = i == 0 ? People + first : i == 1 ? People + second : "";
            spots[i] = new VenueSpot(spot, words[i].Item1, words[i].Item2, at[i], model);
        }
        return new Venue(id, city, kind, name, door, room, floor, wall, accent, props, spots);
    }

    /// <summary>A kit model sized by its longest side in metres.</summary>
    private static VenueProp Item(string model, float x, float z, float metres, float degrees = 0, float lift = 0, bool solid = true) =>
        new(model, new Vector2(x, z), metres, degrees, solid, lift, true);

    /// <summary>A piece built from shapes, standing at a point.</summary>
    private static VenueProp Built(string piece, float x, float z, float degrees = 0) =>
        new(VenuePieces.Prefix + piece, new Vector2(x, z), 0, degrees);

    /// <summary>The venue with one spot drawn as a built piece, moved by offset from where it is used.</summary>
    private static Venue Showing(this Venue venue, int spot, string piece, float degrees = 0, Vector2 offset = default)
    {
        var spots = venue.Spots.ToArray();
        spots[spot] = spots[spot] with { Model = piece == "board" ? piece : VenuePieces.Prefix + piece, Degrees = degrees, Offset = offset };
        return venue with { Spots = spots };
    }

    /// <summary>Two arcades of stalls around a fountain.</summary>

    private static Venue Mall(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>();
        foreach (float x in new[] { -19f, -11f, 11f, 19f })
        {
            props.Add(Item(Shop + "clothing-rack", x, -12, 2.6f));
            props.Add(Item(Shop + "clothing-table", x, -8, 2.4f));
            props.Add(Item(Shop + "mannequin", x + 2.6f, -12, 1.1f));
            props.Add(Item(Shop + "display-small", x, 9, 2.4f));
            props.Add(Item(Furniture + "pottedPlant", x + 3, 3, 1.1f));
        }
        for (int i = 0; i < 4; i++)
            props.Add(Item(Shop + "gacha-machine", 22, -3 + i * 2f, 1.5f, -90));
        props.Add(Item(Furniture + "benchCushion", -5, 3, 2.4f));
        props.Add(Item(Furniture + "benchCushion", 5, 3, 2.4f));
        props.Add(Item(Shop + "column", -5, -9, 1.6f));
        props.Add(Item(Shop + "column", 5, -9, 1.6f));
        props.Add(new(People + "character-female-a", new Vector2(-16, -5), 2.7f, 30));
        props.Add(new(People + "character-male-b", new Vector2(14, 6), 2.7f, -120));
        props.Add(new(People + "character-female-f", new Vector2(8, -10), 2.7f));
        return Make(city, id, VenueKind.Mall, name, door, new Vector2(52, 30), new Color("5a5468"), new Color("6e6486"),
            accent, props, words,
            new Vector2[] { new(-13, -5), new(7, 4), new(0, 0.8f), new(-10, -1), new(20.5f, -1), new(23, -13) },
            "character-female-c", "character-male-c").Showing(3, "directory") with { Fountain = new Vector2(0, -2) };
    }

    /// <summary>A departure lounge with craft standing at the far end.</summary>
    private static Venue Airport(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>
        {
            Built("cargoplane", -10, -11),
            Built("airliner", 9, -11, 180),
            Built("baggagecart", 19, -10),
            Item(Furniture + "desk", -20, 0, 3f, 90),
            Item(Furniture + "desk", -20, 6, 3f, 90),
            Item(Furniture + "computerScreen", -20, 0, 1.2f, 90, 1.2f, false),
        };
        for (int row = 0; row < 3; row++)
        {
            foreach (float x in new[] { -7f, 7f })
                props.Add(Built("gateseats", x, 1 + row * 4, 180));
        }
        for (int i = 0; i < 5; i++)
            props.Add(Item(Furniture + "cardboardBoxClosed", 18 + i % 3 * 1.4f, 7 + i / 3 * 1.4f, 1.2f, i * 20));
        props.Add(new(People + "character-male-g", new Vector2(14, 0), 2.7f, -90));
        props.Add(new(People + "character-female-e", new Vector2(-13, 9), 2.7f, 60));
        return Make(city, id, VenueKind.Airport, name, door, new Vector2(50, 32), new Color("39485c"), new Color("4a6078"),
            accent, props, words,
            new Vector2[] { new(-2, -4), new(16, 6), new(14, -4), new(-10, -3.6f), new(-18, 3), new(23, -3) },
            "character-female-d", "character-male-d").Showing(2, "board");
    }

    /// <summary>A classroom with a library corner.</summary>
    private static Venue School(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>
        {
            Item(Furniture + "desk", 0, -7, 3.2f),
            Item(Furniture + "chairDesk", 0, -8.4f, 1.2f),
            Item(Furniture + "bookcaseClosedWide", -15, -10, 2.8f),
            Item(Furniture + "bookcaseClosedWide", -12, -10, 2.8f),
            Item(Furniture + "bookcaseOpen", -17, -5, 2f, 90),
            Item(Furniture + "rugRounded", -13, -5, 6f, 0, 0, false),
            Item(Furniture + "table", 14, -6, 2.6f),
            Item(Furniture + "laptop", 14, -6, 0.9f, 0, 1.05f, false),
            Item(Furniture + "trashcan", 16, 9, 0.8f),
        };
        for (int row = 0; row < 3; row++)
        {
            foreach (float x in new[] { -8f, -3f, 3f, 8f })
            {
                props.Add(Item(Furniture + "tableCoffee", x, -2 + row * 4, 2f));
                props.Add(Item(Furniture + "chair", x, -0.8f + row * 4, 0.9f, 180));
            }
        }
        props.Add(new(People + "character-female-a", new Vector2(14, 4), 2.7f, -60));
        return Make(city, id, VenueKind.School, name, door, new Vector2(38, 24), new Color("6b5540"), new Color("7d8f86"),
            accent, props, words,
            new Vector2[] { new(3.5f, -7), new(-13, 3), new(-4, -10.5f), new(-13.5f, -8.5f), new(14, -5), new(-17.5f, -11) },
            "character-female-b", "character-male-a");
    }

    /// <summary>Aisles of shelves with freezers and a till.</summary>
    private static Venue Store(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>
        {
            Item(Shop + "display-fruit", -10, -7, 3f),
            Item(Shop + "display-bread", -5, -7, 3f),
            Item(Shop + "cash-register", -12, 5, 2.4f, 90),
            Item(Shop + "shopping-cart", -8, 8, 1.3f, 30),
            Item(Shop + "shopping-basket", -6.5f, 8.5f, 0.8f),
            Item(Shop + "hand-truck", 14, 8, 1f),
        };
        for (int i = 0; i < 3; i++)
        {
            props.Add(Item(Shop + "freezers-standing", 8 + i * 3.2f, -10, 3f));
            props.Add(Item(Shop + "shelf-boxes", -3 + i * 6, 0, 3f, 90));
            props.Add(Item(Shop + "shelf-bags", -3 + i * 6, 4, 3f, 90));
        }
        props.Add(Item(Shop + "display-cans", 13, 2, 2.4f, -90));
        props.Add(Item(Shop + "freezer", 13, -3, 2.6f, -90));
        props.Add(new(People + "character-male-e", new Vector2(-14, 5), 2.7f, 90));
        return Make(city, id, VenueKind.Store, name, door, new Vector2(34, 24), new Color("7a705c"), new Color("5f7a66"),
            accent, props, words,
            new Vector2[] { new(-9, 3), new(6, 7), new(-10, -5.5f), new(-5, -5.5f), new(3, -8), new(-15.5f, -10.5f) },
            "character-male-b", "character-female-e").Showing(4, "priceboard");
    }

    /// <summary>A raised stage facing rows of seats.</summary>
    private static Venue Theater(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>();
        for (int row = 0; row < 4; row++)
        {
            foreach (float x in new[] { -6.6f, 6.6f })
                props.Add(Built("theaterseats", x, -1 + row * 3.2f));
        }
        props.Add(Item(Furniture + "speaker", -12, -7, 1.4f));
        props.Add(Item(Furniture + "speaker", 12, -7, 1.4f));
        props.Add(Item(Furniture + "coatRackStanding", 16, 10, 0.9f));
        props.Add(new(People + "character-female-f", new Vector2(-4, -11), 2.7f, 20, false, 1f));
        props.Add(new(People + "character-male-g", new Vector2(4, -11), 2.7f, -30, false, 1f));
        return Make(city, id, VenueKind.Theater, name, door, new Vector2(38, 30), new Color("4a2630"), new Color("3a1d2b"),
            accent, props, words,
            new Vector2[] { new(14.5f, -4), new(0, 11), new(0, -6.5f), new(-17.5f, 2), new(-16, -5), new(17.5f, -6) },
            "character-female-c", "character-male-c").Showing(3, "posters", 90, new Vector2(-1.2f, 0))
            .Showing(4, "spotlight") with { Stage = new Rect2(-14, -15, 28, 7) };
    }

    /// <summary>An open quay with ships alongside and stacked containers.</summary>
    private static Venue Seaport(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>
        {
            Item(Boats + "ship-cargo-a", -12, -13, 22f, 90, 0, false),
            Item(Boats + "boat-fishing-small", 8, -10, 6f, 90, 0, false),
            Item(Boats + "boat-tug-a", 22, -13, 9f, -90, 0, false),
            Item(Boats + "buoy", 2, -16, 1.4f, 0, 0, false),
            Built("crates", -22, 2),
            Built("crates", -14, 8, 90),
            Item(Boats + "cargo-container-a", 17, 3, 6f),
            Item(Boats + "cargo-container-b", 17, 7, 6f),
            Item(Boats + "cargo-container-c", 24, 10, 6f, 90),
            Built("crates", -5, 9, 30),
        };
        props.Add(new(People + "character-male-e", new Vector2(-18, -3), 2.7f, 180));
        return Make(city, id, VenueKind.Seaport, name, door, new Vector2(56, 36), new Color("5c5f66"), new Color("6b5a44"),
            accent, props, words,
            new Vector2[] { new(-2, -3), new(12, 8), new(-10, -5), new(8, -5), new(6, 3), new(-26, 15) },
            "character-female-d", "character-male-d").Showing(4, "manifest") with { Water = new[] { new Rect2(-28, -18, 56, 12) } };
    }

    /// <summary>Paddocks either side of a central path.</summary>
    private static Venue Zoo(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        Rect2[] pens =
        {
            new(-27, 11, 9, 7), new(-16, 12, 9, 6), new(-27, -17, 16, 11), new(-7, -17, 14, 11), new(11, -17, 16, 11), new(-27, -1, 16, 11), new(11, -1, 16, 11),
        };
        var props = new List<VenueProp>
        {
            Item(Animals + "elephant", -19, -11, 6.5f, 20, 0, false),
            Item(Animals + "giraffe", 0, -12, 4.8f, 0, 0, false),
            Item(Animals + "panda", 19, -11, 3.6f, -20, 0, false),
            Item(Animals + "lion", -19, 4, 4.4f, 40, 0, false),
            Item(Animals + "zebra", 17, 3, 3.8f, -40, 0, false),
            Item(Animals + "zebra", 22, 6, 3.3f, 10, 0, false),
            Item(Animals + "monkey", -21.5f, 14.5f, 3.2f, 30, 0, false),
            Item(Animals + "penguin", -13, 15, 1.6f, -30, 0, false),
            Item(Animals + "penguin", -10.5f, 14, 1.4f, 40, 0, false),
            Item(Nature + "tree_default", -9, -3, 3f),
            Item(Nature + "tree_oak", 9, -3, 3f),
            Item(Nature + "tree_oak", -25, 15, 3f, 0, 0, false),
            Item(Nature + "tree_default", 25, 14, 3f),
            Item(Coaster + "stall-information", 8, 11, 3f),
        };
        return Make(city, id, VenueKind.Zoo, name, door, new Vector2(58, 38), new Color("4f7a44"), new Color("6b5a3a"),
            accent, props, words,
            new Vector2[] { new(-9, 2), new(5, 5), new(-19, -5.2f), new(0, -5.2f), new(19, -5.2f), new(27, 17) },
            "character-male-b", "character-female-a") with { Pens = pens };
    }

    /// <summary>Rides at the back, stalls at the sides and a midway up the middle.</summary>
    private static Venue ThemePark(string city, string id, string name, WorldPoint door, Color accent, (string, string)[] words)
    {
        var props = new List<VenueProp>
        {
            Item(Coaster + "stall-food", -20, 2, 4f, 90),
            Item(Coaster + "stall-drinks", -20, 9, 4f, 90),
            Item(Coaster + "stall-information", 20, 2, 4f, -90),
            Item(Coaster + "stall-toilets", 20, 9, 4f, -90),
            Item(Coaster + "bench", -7, 6, 2.2f),
            Item(Coaster + "bench", 7, 6, 2.2f),
            Item(Coaster + "trash", 9, 6, 0.8f),
            Item(Coaster + "tree-large", -26, -3, 3.5f),
            Item(Coaster + "tree-large", 26, -3, 3.5f),
            Item(Coaster + "flowers", -9, 13, 3f, 0, 0, false),
            Item(Coaster + "flowers", 9, 13, 3f, 0, 0, false),
            Built("coaster", 13, -13),
        };
        props.Add(new(People + "character-female-e", new Vector2(-12, 8), 2.7f, 90));
        props.Add(new(People + "character-male-g", new Vector2(13, -2), 2.7f, -150));
        return Make(city, id, VenueKind.ThemePark, name, door, new Vector2(58, 38), new Color("7a6a58"), new Color("6a4a8a"),
            accent, props, words,
            new Vector2[] { new(-4, -6), new(4, 9), new(-14, -8), new(12, -9), new(-17.5f, 2), new(-27, -17) },
            "character-female-b", "character-male-a") with { Wheel = new Vector2(-14, -13) };
    }
}
