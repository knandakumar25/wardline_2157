using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// The ten venues of the nine compact cities. Each stands near its city's arrival hub, on the side of the
/// hub's road that holds no residents or fights. The layouts are Los Angeles's; a city supplies the names and
/// words. For each venue, in the order museum, station, mall, airport, school, store, theater, seaport, zoo
/// and theme park, the words are: its name, the first person and their line, the second person and theirs,
/// then the lines for its three things to look at and its hidden item.
/// </summary>
public static partial class VenueCatalog
{
    /// <summary>Every compact city's venues.</summary>
    private static IEnumerable<Venue> CompactCities()
    {
        var all = new List<Venue>();
        all.AddRange(Town("kyoto", "kyo", 20000, 20000, KyotoWords));
        all.AddRange(Town("mumbai", "mum", 12000, 20000, MumbaiWords));
        all.AddRange(Town("honolulu", "hon", 12000, 20000, HonoluluWords));
        all.AddRange(Town("dubai", "dub", 20000, 20000, DubaiWords));
        all.AddRange(Town("luanda", "lua", 12000, 20000, LuandaWords));
        all.AddRange(Town("beirut", "bei", 12000, 20000, BeirutWords));
        all.AddRange(Town("rio", "rio", 20000, 12000, RioWords));
        all.AddRange(Town("reykjavik", "rey", 12000, 12000, ReykjavikWords));
        all.AddRange(Town("sydney", "syd", 12000, 12000, SydneyWords));
        return all;
    }

    /// <summary>One city's ten venues around its hub.</summary>
    private static IEnumerable<Venue> Town(string city, string prefix, double hubX, double hubY, string[][] words)
    {
        // Northern hubs keep their people to the north, southern ones to the south.
        bool northern = hubY < 16000;
        WorldPoint Door(int east, int row) => new(hubX + east, hubY + (northern ? (row == 0 ? 110 : 230) : (row == 0 ? -60 : -190)));
        // Six things to use: two people, three things to look at, one hidden item.
        (string, string)[] Six(int venue, string third, string fourth, string fifth, string hidden)
        {
            string[] w = words[venue];
            return new[] { (w[1], w[2]), (w[3], w[4]), (third, w[5]), (fourth, w[6]), (fifth, w[7]), (hidden, w[8]) };
        }

        var m = Six(0, "Street Model", "Survey Drone", "Founders' Shelf", "Paper Crane");
        yield return Museum(city, prefix + "_museum", words[0][0], Door(-128, 0), new Color("e8bd76"), m[0], m[1], m[2], m[3], m[4], m[5]);
        var s = Six(1, "Departure Board", "Ticket Window", "Waiting Train", "Old Ticket");
        yield return Station(city, prefix + "_station", words[1][0], Door(-384, 1), new Color("4edee5"), s[0], s[1], s[2], s[3], s[4], s[5]);
        yield return Mall(city, prefix + "_mall", words[2][0], Door(-256, 0), new Color("ff7ab0"),
            Six(2, "Fountain", "Store Directory", "Toy Machine", "Lost Locket"));
        yield return Airport(city, prefix + "_airport", words[3][0], Door(-128, 1), new Color("6ab8ff"),
            Six(3, "Flight Board", "Cargo Craft", "Check-in Desk", "Boarding Pass"));
        yield return School(city, prefix + "_school", words[4][0], Door(128, 0), new Color("ffd166"),
            Six(4, "Chalkboard", "Library Shelf", "Class Computer", "Secret Note"));
        yield return Store(city, prefix + "_store", words[5][0], Door(256, 0), new Color("7be07a"),
            Six(5, "Fruit Stand", "Bread Shelf", "Price Board", "Old Coupon"));
        yield return Theater(city, prefix + "_theater", words[6][0], Door(-384, 0), new Color("ff5d5d"),
            Six(6, "The Stage", "Poster Wall", "Spotlight", "Script Page"));
        yield return Seaport(city, prefix + "_seaport", words[7][0], Door(128, 1), new Color("4fd8c8"),
            Six(7, "Cargo Ship", "Fishing Boat", "Manifest Board", "Bottle Message"));
        yield return Zoo(city, prefix + "_zoo", words[8][0], Door(-256, 1), new Color("a6e06a"),
            Six(8, "Elephant", "Giraffe", "Panda", "Keeper's Badge"));
        yield return ThemePark(city, prefix + "_themepark", words[9][0], Door(256, 1), new Color("c58bff"),
            Six(9, "Ferris Wheel", "Roller Coaster", "Food Stall", "Lucky Token"));
    }

    private static readonly string[][] KyotoWords =
    {
        new[] { "Gion Memory House", "Curator Sayuri", "Every object here was carried out of a burning room by someone.", "Student Haruki", "I am copying the map of the old streets before anyone forgets them.",
            "The Lantern Quarter in miniature, every roof tile glued by its own neighbours.", "A surveyor drone that once hovered over the temple roofs.", "Family registers, recipe books and a box of festival masks.", "A crane folded from an occupation notice, turned inside out." },
        new[] { "Fushimi Line Station", "Conductor Daigo", "We run by the old timetable. People like knowing when.", "Traveler Mio", "I am going to see my aunt. A year ago that needed a permit.",
            "Canal Line on time. Mountain Line resumes on Sunday.", "A paper sign says: pay what you can, or bow and pass.", "The doors are repainted the red of the shrine gates.", "A ticket to Arashiyama, dated for the maple season that was cancelled." },
        new[] { "Shijo Arcade", "Fan Maker Kaede", "Bamboo, paper and patience. The machines never learned the third.", "Shopper Sora", "I forgot how loud a happy street can be.",
            "Water runs over river stones carried up from the Kamo.", "The names are brushed by hand, one new shop each week.", "It gives a paper fortune. Mine said small luck, which is plenty.", "A brocade charm pouch with a child's name stitched inside." },
        new[] { "Kamo Air Terminal", "Pilot Akari", "From above, the lantern rows are the first thing I look for.", "Porter Jiro", "Tea chests, mostly. The world missed our tea.",
            "Sapporo boarding. Los Angeles delayed. Sydney on time.", "Seed stock and school books, wrapped against the rain.", "Travellers leave folded cranes on the counter for the crews.", "A boarding pass marked evacuation, never torn." },
        new[] { "Higashiyama Terrace School", "Teacher Natsuko", "We practise brushwork again. Slow hands, clear heads.", "Pupil Ren", "My lantern fell over in class. Nobody was angry.",
            "Today: the flood marks on the bridge, and how to read them.", "Picture scrolls that spent the occupation under floorboards.", "It still asks for a permit number. We tell it no.", "A note in tiny writing: the persimmons behind the wall are ripe." },
        new[] { "Lantern Lane Market", "Grocer Heita", "First bamboo shoots of the year. Smell the hill on them.", "Customer Fumi", "I buy tofu for two now. My brother came home.",
            "Persimmons and yuzu from the terrace gardens.", "Rice flour buns, still warm, stamped with a maple leaf.", "Prices are written on wooden slips. Some are blank.", "A coupon for a sweet shop that burned. They are rebuilding." },
        new[] { "Maple Stage Theater", "Director Shino", "Masks let us say what our faces could not.", "Usher Kanta", "Shoes off, please. Some habits we are glad to have back.",
            "A painted pine stands behind the stage, restored branch by branch.", "Posters for a dance that was forbidden, now showing nightly.", "A searchlight lens that now lights only dancers.", "A line added in red: the river remembers." },
        new[] { "Canal Lock Landing", "Barge Master Sumire", "The locks open for anyone now. Just call out.", "Docker Takumi", "Sake barrels going down, medicine coming up.",
            "A river freighter loaded with timber for the new roofs.", "Its lamp once lured sweetfish. Tonight it will again.", "Barge names are painted back where the numbers were.", "A bottle from upstream: the mountain village is safe." },
        new[] { "Arashiyama Animal Refuge", "Keeper Makoto", "The forest hid more animals than any soldier guessed.", "Visitor Yuna", "I promised my daughter a real elephant. Here she is.",
            "She sways to the sound of the temple bell.", "He eats from the treetops and ignores all of us.", "Bamboo grows faster than he can eat it, though he tries.", "A wooden name tag worn by the night keeper." },
        new[] { "Moonbridge Park", "Operator Kasumi", "At the top you can see all five bonfire hills.", "Kid Taiga", "The coaster goes past the lanterns so fast they look like one.",
            "Each car is painted for a different festival.", "Built from the rails of the old funicular.", "Grilled rice dumplings with sweet soy sauce.", "A festival token with a fox on one side." },
    };

    private static readonly string[][] MumbaiWords =
    {
        new[] { "Fort Memory Museum", "Curator Farida", "We ask each visitor to add one story. Yours can wait until you are ready.", "Student Kabir", "My grandfather drove one of the red buses in that model.",
            "The old Fort streets in miniature, down to the tea stalls.", "A drone pulled from the harbour and dried out for all to see.", "Mill pay books, wedding photographs and a harmonium with no keys.", "A paper crane folded from a ration card." },
        new[] { "Victoria Viaduct Station", "Conductor Vikram", "Mind the gap, mind your bags, and welcome back.", "Traveler Meera", "Seven million used to ride each day. We are rebuilding the habit.",
            "Harbour Line on time. Western Line running slow for repairs.", "A queue forms from habit, though rides are free.", "Garlands hang from the front of the first train.", "A season pass with a smiling face, long expired." },
        new[] { "Crawford Galleria", "Tailor Nasreen", "Bring me the old uniform. I will make it into something kind.", "Shopper Arjun", "I came for one bangle and stayed four hours.",
            "Children float paper boats in the basin.", "Shop names appear in four scripts again.", "It plays a film song with every prize.", "A silver anklet with one bell missing." },
        new[] { "Sahar Sky Terminal", "Pilot Anjali", "The monsoon does not care who won. I still respect it.", "Porter Ramesh", "Mangoes going out. Engineers coming home.",
            "Dubai boarding. Kyoto on time. Luanda delayed by rain.", "Pump parts for the flood gates, strapped down tight.", "A plate of sweets for whoever lands next.", "A boarding pass with a phone number written on the back." },
        new[] { "Girgaon Free School", "Teacher Savita", "We teach in the morning and repair the roof in the evening.", "Pupil Imran", "I can read the sea gauge now. It said we are safe.",
            "Today: tides, fractions and who built the viaducts.", "Story books wrapped in plastic against the rains.", "It runs on a bicycle battery and goodwill.", "A folded note: cricket after class, bring the good ball." },
        new[] { "Bhuleshwar Bazaar Store", "Grocer Yusuf", "Fresh coriander. You can smell it from the door, which is the point.", "Customer Lata", "I bargain again. It feels like being alive.",
            "Mangoes, custard apples and limes piled high.", "Soft buns from a bakery older than the occupation.", "Chalk prices, rubbed out and lowered each evening.", "A coupon for a free cup of tea at a stall long gone." },
        new[] { "Marine Lines Theater", "Director Zoya", "Our play has seven songs and one very loud villain.", "Usher Dinesh", "Cheer whenever you like. We missed the noise.",
            "A painted sea curves behind the stage.", "Hand painted film posters, bright as they ever were.", "Its glass came from a lighthouse.", "A lyric struck out by a censor and written back larger." },
        new[] { "Sassoon Harbour Quay", "Captain Fatima", "The blockade boats are scrap now. Good scrap.", "Docker Suresh", "Heavy loads, light heart. The wages are real.",
            "A grain ship, the third this week.", "Painted eyes on the bow so it can find its way home.", "Arrivals in chalk, with the boat owners' names.", "A bottle message: the islands are free too." },
        new[] { "Byculla Animal Refuge", "Keeper Joseph", "We fed them from our own kitchens. They remember who came.", "Visitor Priya", "The whole lane saved scraps for that elephant.",
            "She sprays water at anyone who stands too near.", "His shade is the most popular seat in the garden.", "He sleeps through the trains.", "A brass badge polished every morning since." },
        new[] { "Chowpatty Fun Ground", "Operator Rukmini", "From the top you see the whole curve of the bay.", "Kid Aarav", "Again. Please. One more time.",
            "Every car carries the name of a mill neighbourhood.", "Its track is made from retired viaduct rail.", "Spicy puffed rice in paper cones.", "A token stamped with a little boat." },
    };

    private static readonly string[][] HonoluluWords =
    {
        new[] { "Chinatown Story House", "Curator Leilani", "These stories were told at kitchen tables. Now they have walls.", "Student Keoni", "I am recording my tutu reading her own letters.",
            "The harbour streets before the towers went dark.", "A drone that washed up on the reef.", "Feather lei, ukulele strings and a fisherman's ledger.", "A crane folded from a curfew leaflet." },
        new[] { "Iolani Rail Station", "Conductor Makoa", "Trade winds at every open window. No extra charge.", "Traveler Nani", "I am riding to the end just to see the sea.",
            "Windward Line on time. Harbour Line every ten minutes.", "A jar for fare, or for anyone short of one.", "Fresh flower garlands hang by the doors.", "A day pass with sand still stuck to it." },
        new[] { "Ala Moana Arcade", "Shell Stringer Malia", "Each lei takes an afternoon. I have afternoons again.", "Shopper Kai", "Shave ice first, errands later.",
            "Koi drift where the coins fall.", "Family shops are listed first, by popular demand.", "It gives out tiny wooden turtles.", "A shell necklace knotted by small hands." },
        new[] { "Kalaeloa Sky Terminal", "Pilot Healani", "Islands need wings. We have them back.", "Porter Ikaika", "Seed potatoes, solar panels and one very patient goat.",
            "Los Angeles boarding. Sydney on time. Kyoto delayed.", "Medicine for the outer islands, packed in coolers.", "A bowl of candies and a sign: welcome home.", "A boarding pass with a flower pressed inside." },
        new[] { "Manoa Valley School", "Teacher Kalani", "Half the lesson is indoors. The rest is in the taro patch.", "Pupil Noa", "I found the mountain's name on a map. They had erased it.",
            "Today: star paths, then long division.", "Books in two languages, shelved side by side.", "Salt air got in. It still runs.", "A note: surf is up after the bell." },
        new[] { "Maunakea Street Market", "Grocer Peni", "Poi made this morning. Do not argue, taste it.", "Customer Alana", "I used to count cans. Now I count guavas.",
            "Pineapple, papaya and apple bananas.", "Sweet rolls, sold out by noon most days.", "A chalk board that also lists who needs help.", "A coupon for a plate lunch counter that is reopening." },
        new[] { "Trade Wind Playhouse", "Director Moana", "The chant opens the show. Please stand for it.", "Usher Lono", "Back doors stay open so the breeze can watch.",
            "A green valley painted across the back wall.", "Dance troupe posters, layered like a reef.", "Salvaged from a patrol boat and much improved.", "A verse the soldiers never understood." },
        new[] { "Kewalo Basin Wharf", "Captain Iolana", "First boat out at dawn. Last one in sings.", "Docker Kimo", "Containers from the mainland. Real ones, not ration crates.",
            "A freighter riding low with rice and timber.", "A sampan with new paint and an old engine.", "Catch of the day, shared by the whole street.", "A bottle message: the voyaging canoe reached the far island." },
        new[] { "Kapiolani Animal Refuge", "Keeper Kaleo", "They rode out the worst of it in a school gym.", "Visitor Pua", "My keiki keep asking if the giraffe can surf.",
            "She likes to be hosed down at noon.", "She has found the one shady tree.", "Not an island native, but very relaxed about it.", "A keeper's whistle and badge on a faded cord." },
        new[] { "Sunset Reef Park", "Operator Wailani", "Time your ride for sunset. You will thank me.", "Kid Makana", "You can see whales from the top. I think.",
            "Each car is painted like a reef fish.", "The big drop faces the ocean.", "Malasadas rolled in sugar, two to a bag.", "A token shaped like a sea turtle." },
    };

    private static readonly string[][] DubaiWords =
    {
        new[] { "Deira Heritage House", "Curator Mariam", "Before the towers there were pearl divers. Start with them.", "Student Faisal", "I am measuring the wind towers to build one at home.",
            "The creek and its souks, modelled in clay and palm wood.", "A desert patrol drone, still full of sand.", "Pearl scales, trade letters and a falcon's hood.", "A crane folded from a water permit." },
        new[] { "Creek Line Station", "Conductor Hamdan", "Cool carriages, open doors, no checkpoints.", "Traveler Aisha", "I cross the city to drink tea with my mother. Just that.",
            "Creek Line on time. Dune Line delayed by sand.", "A sign says the barriers stay open.", "The windows are tinted against the noon sun.", "A silver travel card, scratched by keys." },
        new[] { "Wind Tower Galleria", "Perfumer Latifa", "Rose, oud and a little defiance.", "Shopper Tariq", "I came for the cool air and bought a lantern.",
            "In a desert, running water is the best thing on show.", "New traders are added in gold paint.", "It hands out little brass camels.", "A gold bangle engraved with two names." },
        new[] { "Marmoom Sky Terminal", "Pilot Sana", "Sandstorm at noon, clear by three. We wait.", "Porter Bilal", "Dates going out, pump valves coming in.",
            "Mumbai boarding. Beirut on time. Luanda delayed.", "Desalination parts, the most welcome cargo there is.", "A coffee pot is kept warm for arrivals.", "A boarding pass for a family of six, never used." },
        new[] { "Al Fahidi School", "Teacher Noura", "Arithmetic in the morning, stars in the evening.", "Pupil Zayed", "My falcon drawing got a gold mark.",
            "Today: how a wind tower cools a room.", "Poetry kept in a flour sack for a year.", "It was rescued from a flooded office.", "A note: meet at the abra steps at four." },
        new[] { "Spice Lane Market", "Grocer Ibrahim", "Saffron is back. A pinch is a celebration.", "Customer Shamma", "I buy enough for the neighbours. They did it for me.",
            "Dates, figs and melons from the inland farms.", "Flat bread straight from a clay oven.", "Prices are chalked in two scripts.", "A coupon for camel milk ice, a lost delicacy." },
        new[] { "Desert Lantern Theater", "Director Hind", "Our storyteller needs no microphone.", "Usher Salem", "Cushions at the front are for the old and the very young.",
            "Painted dunes under a sky of pin lamps.", "Posters for poetry nights, once banned.", "A lamp from a dune rover, aimed at the poet.", "A verse ending: the sand keeps no masters." },
        new[] { "Jebel Ali Quay", "Captain Khawla", "Wooden boats outlasted their steel patrols.", "Docker Ravi", "Twelve years on these docks. This is the best one.",
            "A cargo ship with solar parts for the whole coast.", "A creek boat smelling of cardamom.", "The harbour master writes every name in ink.", "A bottle message from across the gulf: send dates." },
        new[] { "Oryx Springs Refuge", "Keeper Rashid", "Shade and water. We never let either run out.", "Visitor Omar", "The children queue before the gate opens.",
            "Her mud bath is the envy of the afternoon.", "He finds the highest leaves in the oasis.", "He has the coolest corner and knows it.", "A leather badge stiff with salt and sun." },
        new[] { "Mirage Dune Park", "Operator Dana", "The wheel runs after dark, when the air is kind.", "Kid Hamad", "The coaster feels like riding dunes with no sand in your shoes.",
            "Its lamps spell welcome in turn.", "Built to follow the shape of a great dune.", "Honey dumplings, sticky and worth it.", "A token with an oryx on it." },
    };

    private static readonly string[][] LuandaWords =
    {
        new[] { "Fortress Hill Museum", "Curator Esperança", "A people who keep their songs can rebuild their streets.", "Student Mateus", "I drew every house on my hill from memory.",
            "The bay and its hillsides, each roof made from tin offcuts.", "A harbour drone tangled in a fishing net.", "Drum skins, school reports and a sailor's trunk.", "A crane folded from an eviction notice." },
        new[] { "Bungo Line Station", "Conductor Domingos", "Sit, stand or sing. We leave when the bell rings.", "Traveler Luzia", "The line reaches my village again. I packed gifts.",
            "Coast Line on time. Inland Line leaves at dusk.", "A painted sign: children and elders ride first.", "Its roof carries panels that power the platform.", "A ticket stub kept inside a prayer card." },
        new[] { "Kinaxixi Arcade", "Seamstress Graça", "Loud colours. We have had enough of grey.", "Shopper Nelson", "I came to hear the music from the record stall.",
            "Cool water under a tiled star.", "The names are painted in every colour of cloth.", "It dispenses tiny carved animals.", "A beaded bracelet in three colours." },
        new[] { "Quatro Sky Terminal", "Pilot Irene", "The bay looks like a smile from up there.", "Porter Joaquim", "Coffee out, turbine blades in.",
            "Rio boarding. Dubai on time. Sydney delayed.", "Vaccines, kept cold and counted twice.", "A radio plays for people waiting on family.", "A boarding pass with a child's drawing of the plane." },
        new[] { "Baixa Community School", "Teacher Rosário", "Every desk was carried back by hand.", "Pupil Kiala", "I can spell turbine now. And fix a small one.",
            "Today: the tides of the bay and our two hundred bones.", "Books printed on the old newspaper press.", "Its fan is louder than the lesson.", "A note: football on the sand at five." },
        new[] { "Roque Corner Market", "Grocer Manuel", "Sweet potatoes still warm from the field.", "Customer Teresa", "My basket is heavy and I am not complaining.",
            "Bananas, mangoes and passion fruit.", "Cassava bread from the women's oven.", "Prices agreed by the whole street on Sundays.", "A coupon for ice from a factory long closed." },
        new[] { "Semba Hall", "Director Cecília", "If the audience does not dance, we have failed.", "Usher Paulo", "Chairs are only a suggestion here.",
            "A painted night bay with real lamps for boats.", "Band posters pasted three deep.", "Once it searched the harbour. Now it finds dancers.", "A lyric: the morning belongs to those who stayed." },
        new[] { "Ilha Harbour Quay", "Captain Ana", "The fishers never stopped. Now they need not hide.", "Docker Sebastião", "Each crane load is someone's new roof.",
            "A ship of cement and school desks.", "Painted blue, so the sea takes it for a friend.", "Catches and arrivals, updated by hand.", "A bottle message from down the coast: the school is open." },
        new[] { "Miramar Animal Refuge", "Keeper António", "We moved them by night in fruit lorries.", "Visitor Lurdes", "I told my grandson elephants were real. He doubted me.",
            "She trumpets when the fruit cart comes.", "She watches the ships go by.", "A long way from home and perfectly content.", "A badge pinned to a keeper's straw hat." },
        new[] { "Restinga Fun Park", "Operator Filomena", "The wheel stops at the top a little longer for sunsets.", "Kid Tomé", "I screamed the whole way. In a good way.",
            "Its cars are painted by the hill schools.", "The track runs out toward the water.", "Grilled corn and fried dough balls.", "A token worn bright by many pockets." },
    };

    private static readonly string[][] BeirutWords =
    {
        new[] { "Hamra Memory House", "Curator Rima", "This city has rebuilt before. The proof is on these shelves.", "Student Karim", "I am collecting the sounds of my street for the next room.",
            "The old quarter with its arches and red roofs.", "A drone that crashed into a fig tree and stayed.", "House keys, hundreds of them, each with a paper tag.", "A crane folded from a checkpoint form." },
        new[] { "Mar Mikhael Station", "Conductor Elias", "No trains ran here for generations. Watch this one go.", "Traveler Lina", "North to see the cedars. I have packed too much bread.",
            "Coast Line on time. Mountain Line waits for snow to clear.", "A sign offers coffee while you wait.", "Volunteers painted a cedar on every door.", "An antique ticket someone's grandmother saved." },
        new[] { "Corniche Galleria", "Bookseller Nour", "Banned titles in the front window, as promised.", "Shopper Ziad", "Three coffees, two cousins, no shopping yet.",
            "Lemons float in the basin for luck.", "Old shop names return beside the new.", "It gives little glass beads against the evil eye.", "A blue glass pendant on a broken chain." },
        new[] { "Cedar Sky Terminal", "Pilot Yara", "People clap when we land. I pretend not to love it.", "Porter Fadi", "Suitcases full of families coming back.",
            "Dubai boarding. Reykjavik on time. Mumbai delayed.", "Generator parts, the city's favourite gift.", "A bowl of sugared almonds for returnees.", "A one way boarding pass, crossed out and kept." },
        new[] { "Sanayeh Garden School", "Teacher Hala", "Three languages before lunch. Four if we are hungry.", "Pupil Tarek", "I planted the lemon tree by the door. It is small.",
            "Today: the sea, the mountain and why bread rises.", "Atlases with the borders pencilled in and rubbed out.", "Charged from a panel on the balcony.", "A note: your turn to water the lemon tree." },
        new[] { "Basta Corner Market", "Grocer Sami", "Thyme from the hills. Take a bunch, argue later.", "Customer Maya", "The bread queue is short and the gossip is long.",
            "Figs, grapes and bitter oranges.", "Flat bread with thyme and oil, still hot.", "Prices change with the generator fuel.", "A coupon for rose ice cream from a famous lost cart." },
        new[] { "Damascus Road Theater", "Director Leila", "A comedy tonight. We have earned it.", "Usher Georges", "If the lights fail, we carry on by candle.",
            "A balcony scene with real laundry lines.", "Posters for singers the radio could not play.", "Held together with wire and affection.", "A joke about soldiers, finally safe to tell." },
        new[] { "Port Qarantina Quay", "Captain Dalia", "This harbour has seen the worst. Today it sees oranges leave.", "Docker Hassan", "We check every container twice. We always will.",
            "A relief ship turned trading ship.", "Blue hull, white stripe, one stubborn engine.", "Every cargo is posted in public now.", "A bottle message: the island took us in, we are well." },
        new[] { "Horsh Animal Refuge", "Keeper Walid", "The pine park sheltered them and us together.", "Visitor Rana", "I come on Fridays to say hello to the lion.",
            "She enjoys apricots more than is dignified.", "His neck clears the old garden wall.", "He has never once been in a hurry.", "A badge with the keeper's prayer beads." },
        new[] { "Raouche Sea Park", "Operator Sara", "Look left at the top for the sea rocks.", "Kid Jad", "My father screamed more than me.",
            "Every car has a different neighbour's balcony painted on it.", "It loops out over the water's edge.", "Sesame bread rings with cheese.", "A token with a little cedar stamped on it." },
    };

    private static readonly string[][] RioWords =
    {
        new[] { "Lapa Memory Museum", "Curator Benedita", "The hills kept this history when the towers would not.", "Student Davi", "My samba school lent the costumes in the next case.",
            "The hillside houses, each painted its true colour.", "A drone brought down by a child's kite line.", "Carnival drums, rent books and a football shirt.", "A crane folded from a demolition order." },
        new[] { "Central do Morro Station", "Conductor Jorge", "All aboard, and yes, the drum stays.", "Traveler Bia", "An hour to the sea and nobody checks my address.",
            "Bay Line on time. Hill Line running every quarter hour.", "The turnstiles are tied open with ribbon.", "Each car was painted by a different school.", "A ticket with a phone number and a small heart." },
        new[] { "Catete Galleria", "Cobbler Dona Zélia", "Dance shoes first. Everything else can wait.", "Shopper Rafa", "I only wanted sandals, then the music started.",
            "Tiles in waves around clear water.", "Stall numbers have been replaced with first names.", "It gives out tiny tambourines.", "A ribbon bracelet with three knots, one untied." },
        new[] { "Guanabara Sky Terminal", "Pilot Camila", "I circle the mountain once, for those coming home.", "Porter Severino", "Costume feathers, medicine and a tuba.",
            "Luanda boarding. Los Angeles on time. Reykjavik delayed.", "Filters for the water works on the hill.", "A guitar is kept for passengers who wait.", "A boarding pass covered in glitter." },
        new[] { "Santa Teresa School", "Teacher Lúcia", "Rhythm is counting. Counting is mathematics.", "Pupil Enzo", "I built a kite that flies higher than the old drones.",
            "Today: rivers of the forest, then percussion.", "Comics and atlases rescued from a flood.", "It only works if you pat it twice.", "A note: rehearsal tonight, do not tell the director." },
        new[] { "Gloria Corner Market", "Grocer Tião", "Passion fruit so ripe it argues back.", "Customer Dalva", "I buy cheese bread for the whole stair.",
            "Papaya, cashew fruit and açaí.", "Cheese bread by the warm handful.", "Prices end with a doodle of the day.", "A coupon for coconut water from a beach kiosk long gone." },
        new[] { "Cinelandia Theater", "Director Vera", "We rehearsed in whispers for a year. Now listen.", "Usher Caio", "The balcony shakes when they dance. It is allowed.",
            "Arches and a paper moon.", "Parade posters from every year but one, now filled.", "Ringed with sequins by the costume crew.", "A verse for the friends who are not here." },
        new[] { "Saude Harbour Quay", "Captain Marina", "The whole bay is ours to cross again.", "Docker Wesley", "Coffee sacks up, turbines down.",
            "A freighter with a mural along its side.", "Green and yellow, with a saint's name on the bow.", "Ships are listed with their cooks' specialities.", "A bottle message: meet us at the next festival." },
        new[] { "Tijuca Animal Refuge", "Keeper Benício", "The forest took care of us. We take care of them.", "Visitor Cida", "My boys think the zebra is painted.",
            "She dances, or so the children insist.", "Monkeys ride on his fence to get a look.", "He naps in every weather.", "A badge tied with a faded ribbon." },
        new[] { "Flamengo Fun Park", "Operator Juliana", "At the top you are level with the statue on the mountain.", "Kid Luan", "Hands up the whole way, or it does not count.",
            "Its cars glow in carnival colours.", "The first hill climbs toward the peak.", "Fried pastries and sugar cane juice.", "A token with a kite on it." },
    };

    private static readonly string[][] ReykjavikWords =
    {
        new[] { "Old Harbour Saga House", "Curator Sigrun", "We wrote everything down. It is an old habit here.", "Student Jon", "I am learning to read my great grandmother's handwriting.",
            "The coloured roofs of the old town under painted northern lights.", "A drone that froze solid on the first winter night.", "Sagas, knitting patterns and a ship's bell.", "A crane folded from a power ration slip." },
        new[] { "Geyser Line Station", "Conductor Olafur", "Heated seats. The earth pays for them.", "Traveler Freya", "I am off to the hot pools and may never return.",
            "South Line on time. Highland Line waits for the plough.", "A sign says the waiting room is warm for anyone.", "Snow still clings to the front coupling.", "A ticket stub used as a bookmark." },
        new[] { "Laugavegur Arcade", "Knitter Asdis", "Each sweater pattern belongs to a family.", "Shopper Bjorn", "It is warm, it is bright, I am staying.",
            "Warm spring water steams in the basin.", "Shop signs are hand carved from driftwood.", "It gives out little wool puffins.", "A carved bone pendant on a leather cord." },
        new[] { "Keflavik Sky Terminal", "Pilot Katrin", "Wind from three directions. A normal day.", "Porter Magnus", "Greenhouse bulbs in, dried fish out.",
            "Sydney boarding. Beirut on time. Rio delayed by ice.", "Turbine seals for the steam works.", "Hot chocolate for delayed travellers.", "A boarding pass kept dry in a wool mitten." },
        new[] { "Hill Street School", "Teacher Helga", "Swimming lessons resume. The pool is hot again.", "Pupil Arni", "I measured the steam pipe. Very carefully.",
            "Today: volcanoes, and the poem for winter.", "More books than chairs, as is proper.", "It hums along on steam power.", "A note: snowball truce ends at noon." },
        new[] { "Frost Corner Market", "Grocer Einar", "Tomatoes grown under glass, in January.", "Customer Gudrun", "I buy candles out of habit, though the lights stay on.",
            "Greenhouse tomatoes and very precious bananas.", "Dark rye bread baked in the warm ground.", "Prices are chalked beside tomorrow's weather.", "A coupon for hot dogs from a beloved lost stand." },
        new[] { "Aurora Theater", "Director Ragnhild", "Long nights make long plays. Get comfortable.", "Usher Snorri", "Boots by the door, please.",
            "Green light ripples across a painted glacier.", "Concert posters layered like winter coats.", "Its beam once hunted boats. Now it finds singers.", "A last line: the light returns." },
        new[] { "Grandi Harbour Quay", "Captain Hrefna", "Ice on the ropes, coffee in the cabin. Perfect.", "Docker Stefan", "Cargo in all weather, and this is good weather.",
            "A supply ship rimed with frost.", "A red trawler that outran the patrols.", "Sea conditions first, arrivals second.", "A bottle message from a northern farm: all sheep accounted for." },
        new[] { "Valley Animal Refuge", "Keeper Gunnar", "Hot spring pipes kept their houses warm all year.", "Visitor Elin", "The penguins are the only ones who like today.",
            "She wears the warmest shed like a coat.", "His stable is the tallest building on the lane.", "He has no complaints about the cold.", "A badge sewn onto a thick wool cap." },
        new[] { "Northern Lights Park", "Operator Thora", "Ride at night and the sky does the decorating.", "Kid Dagur", "My face froze into this smile.",
            "Its cars have little heaters and big windows.", "The track is swept of snow every morning.", "Cinnamon twists and hot cocoa.", "A token with a raven on it." },
    };

    private static readonly string[][] SydneyWords =
    {
        new[] { "Rocks Memory Museum", "Curator Joy", "Some of these stories are far older than the city. Listen first.", "Student Liam", "I am mapping where the creek used to run.",
            "The cove and its sandstone lanes in miniature.", "A drone dredged up from the harbour mud.", "Ferry logs, surf medals and a woven basket.", "A crane folded from a harbour closure notice." },
        new[] { "Circular Cove Station", "Conductor Bruce", "Stand clear of the doors. It is good to say that again.", "Traveler Mina", "West to see my parents. The line was cut for a year.",
            "Coast Line on time. Western Line resumes Monday.", "A note says: no fares, just be kind.", "Its doors are painted by local artists.", "A weekly ticket punched only once." },
        new[] { "Pitt Street Galleria", "Florist Amara", "Banksia and wattle. They came back before we did.", "Shopper Noah", "I walked in for the shade.",
            "Water sheets down a sandstone wall into the basin.", "Returning shopkeepers sign it themselves.", "It hands out little clip-on koalas.", "An opal earring, only one." },
        new[] { "Botany Sky Terminal", "Pilot Charlotte", "Over the heads, then the whole harbour opens up.", "Porter Tane", "Wool out, batteries in.",
            "Honolulu boarding. Luanda on time. Kyoto delayed.", "Fire fighting pumps for the western suburbs.", "A kettle and tin mugs for whoever is waiting.", "A boarding pass with a gum leaf tucked in it." },
        new[] { "Observatory Hill School", "Teacher Ruth", "We hold lessons under the fig tree when we can.", "Pupil Max", "I named the lorikeet that visits. All of them.",
            "Today: bushfire safety, then the Southern Cross.", "Picture books with sand between the pages.", "A magpie swooped it once. It survived.", "A note: lamingtons in the staff room, act natural." },
        new[] { "Paddington Corner Market", "Grocer Nikos", "Stone fruit is in. Summer has officially returned.", "Customer Priti", "I still buy long life milk. Just in case.",
            "Peaches, plums and macadamias.", "Damper and sourdough from the same oven.", "Specials in chalk, with a drawing of a crab.", "A coupon for a meat pie from a shop now flats." },
        new[] { "Harbour Bell Theater", "Director Imogen", "The acoustics are odd and we love them.", "Usher Dylan", "Doors close at seven, or a bit after.",
            "White sails painted against a blue night.", "Band posters stripped back to the oldest and best.", "From a navy tender, now retired into the arts.", "A line pencilled in: this was always ours to tell." },
        new[] { "Walsh Bay Wharf", "Captain Bronwyn", "Ferries first. A harbour city walks on water.", "Docker Sione", "Good crew, fair pay, shade at smoko.",
            "A bulk carrier with grain from the west.", "A green ferry's little cousin, still salty.", "Tides, arrivals and who is bringing lunch.", "A bottle message from up the coast: the reef is recovering." },
        new[] { "Moore Park Animal Refuge", "Keeper Craig", "Smoke, soldiers, floods. They have seen it all off.", "Visitor Kylie", "The kids want to take the panda home.",
            "She has a mud wallow with a view.", "He peers over at the ferries.", "He is not from around here and does not mind.", "A badge on a sun-bleached hat." },
        new[] { "Luna Cove Park", "Operator Bec", "The big smiling gate is next year's project.", "Kid Jai", "You can see the bridge upside down. Almost.",
            "Each car shows a different beach.", "It climbs higher than the old wharf sheds.", "Hot chips with far too much salt.", "A token with a sailing boat on it." },
    };
}
