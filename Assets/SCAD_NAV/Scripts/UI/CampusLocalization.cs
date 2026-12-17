using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using SCADNav.Core;

namespace SCADNav.UI
{
    /// <summary>Small offline phrasebook for common navigation controls and route directions.</summary>
    public static class CampusLocalization
    {
        static readonly Dictionary<string, string[]> Phrases = Build();
        public static event Action LanguageChanged;

        static Dictionary<string, string[]> Build()
        {
            var d = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            void Add(string english, string tanglish, string tamil, string hindi, string telugu)
            { d[english] = new[] { english, tanglish, tamil, hindi, telugu }; }

            Add("Home", "Veedu", "முகப்பு", "होम", "హోమ్");
            Add("Favorites", "Viruppangal", "விருப்பங்கள்", "पसंदीदा", "ఇష్టమైనవి");
            Add("History", "Varalaru", "வரலாறு", "इतिहास", "చరిత్ర");
            Add("Settings", "Amaippugal", "அமைப்புகள்", "सेटिंग्स", "సెట్టింగ్‌లు");
            Add("Search", "Thedal", "தேடல்", "खोजें", "వెతకండి");
            Add("Search rooms, labs, departments…", "Room, lab, department thedu…", "அறை, ஆய்வகம், துறையைத் தேடுங்கள்…", "कमरे, लैब, विभाग खोजें…", "గది, ల్యాబ్, విభాగం వెతకండి…");
            Add("Ask Hopper to find a room, lab or facility…", "Hopper-kitta room, lab, facility thedunga…", "அறை, ஆய்வகம் அல்லது வசதியை ஹாப்பரிடம் கேளுங்கள்…", "हॉपर से कमरा, लैब या सुविधा खोजें…", "హాపర్‌ను గది, ల్యాబ్ లేదా సదుపాయం కోసం అడగండి…");
            Add("Ask Hopper for a room, lab or subject", "Room, lab, subject-a Hopper-kitta kelunga", "அறை, ஆய்வகம் அல்லது பாடத்தை ஹாப்பரிடம் கேளுங்கள்", "हॉपर से कमरा, लैब या विषय पूछें", "గది, ల్యాబ్ లేదా విషయాన్ని హాపర్‌ను అడగండి");
            Add("Listening for your question…", "Kelviya kekkuren…", "உங்கள் கேள்வியைக் கேட்கிறேன்…", "आपका सवाल सुन रहा हूँ…", "మీ ప్రశ్న వింటున్నాను…");
            Add("What class is happening now?", "Ippo enna class nadakkudhu?", "இப்போது என்ன வகுப்பு நடக்கிறது?", "अभी कौन सी कक्षा चल रही है?", "ఇప్పుడు ఏ తరగతి జరుగుతోంది?");
            Add("Find nearby places", "Pakkathula irukkura places thedu", "அருகிலுள்ள இடங்களைக் கண்டுபிடி", "पास की जगहें खोजें", "దగ్గరలోని ప్రదేశాలను కనుగొనండి");
            Add("What is my next class?", "En adutha class enna?", "எனது அடுத்த வகுப்பு என்ன?", "मेरी अगली कक्षा कौन सी है?", "నా తదుపరి తరగతి ఏది?");
            Add("Report a campus issue", "Campus problem report pannunga", "வளாகச் சிக்கலைப் புகாரளிக்கவும்", "कैंपस की समस्या रिपोर्ट करें", "క్యాంపస్ సమస్యను నివేదించండి");
            Add("I couldn’t hear that clearly. Tap the mic and try again, or type your question.", "Sariya kekkala. Mic-a tap panni marubadi try pannunga, illena type pannunga.", "தெளிவாகக் கேட்கவில்லை. மைக்கைத் தட்டி மீண்டும் முயற்சிக்கவும் அல்லது தட்டச்சு செய்யவும்.", "साफ़ सुनाई नहीं दिया। माइक दबाकर फिर कोशिश करें या टाइप करें।", "సరిగ్గా వినిపించలేదు. మైక్‌ను నొక్కి మళ్లీ ప్రయత్నించండి లేదా టైప్ చేయండి.");
            Add("Voice search is available in the Android app. You can type your question here.", "Android app-la voice search irukku. Inga type pannalaam.", "Android செயலியில் குரல் தேடல் உள்ளது. இங்கே தட்டச்சு செய்யலாம்.", "Android ऐप में वॉइस सर्च उपलब्ध है। यहाँ टाइप करலாம்.", "Android యాప్‌లో వాయిస్ సెర్చ్ ఉంది. ఇక్కడ టైప్ చేయండి.");
            Add("Timetable & Floor Board", "Timetable matrum floor board", "வகுப்பு அட்டவணை மற்றும் தள விவரம்", "समय-सारणी और फ़्लोर बोर्ड", "టైమ్‌టేబుల్ మరియు ఫ్లోర్ బోర్డ్");
            Add("Mike’s weekly timetable", "Mike-oda weekly timetable", "மைக் வார அட்டவணை", "माइक की साप्ताहिक समय-सारणी", "మైక్ వారపు టైమ్‌టేబుల్");
            Add("Monday–Friday · classes, rooms & labs", "Monday–Friday · classes, rooms, labs", "திங்கள்–வெள்ளி · வகுப்புகள், அறைகள், ஆய்வகங்கள்", "सोमवार–शुक्रवार · कक्षाएँ, कमरे और लैब", "సోమవారం–శుక్రవారం · తరగతులు, గదులు, ల్యాబ్‌లు");
            Add("Dustin’s floor board · choose a floor to see its subjects and room numbers", "Dustin floor board · floor select panni subjects paarunga", "டஸ்டின் தள விவரம் · பாடங்களையும் அறை எண்களையும் காண தளத்தைத் தேர்ந்தெடுக்கவும்", "डस्टिन फ़्लोर बोर्ड · विषय और कमरे देखने के लिए फ़्लोर चुनें", "డస్టిన్ ఫ్లోర్ బోర్డ్ · విషయాలు, గది నంబర్లు చూడటానికి ఫ్లోర్ ఎంచుకోండి");
            Add("Classes on", "Indha floor-la classes", "இந்தத் தள வகுப்புகள்", "इस फ़्लोर की कक्षाएँ", "ఈ ఫ్లోర్ తరగతులు");
            Add("Room & lab subject directory", "Room, lab subject list", "அறை மற்றும் ஆய்வகப் பாடப் பட்டியல்", "कमरे और लैब के विषय", "గది మరియు ల్యాబ్ విషయాల జాబితా");
            Add("Open floor map", "Floor map open pannunga", "தள வரைபடத்தைத் திறக்கவும்", "फ़्लोर नक्शा खोलें", "ఫ్లోర్ మ్యాప్ తెరవండి");
            Add("Starting ARCore…", "ARCore start aagudhu…", "ARCore தொடங்குகிறது…", "ARCore शुरू हो रहा है…", "ARCore ప్రారంభమవుతోంది…");
            Add("Move phone slowly to start AR", "AR start aaga phone-a medhuva nagarthunga", "AR தொடங்க கைப்பேசியை மெதுவாக நகர்த்துங்கள்", "AR शुरू करने के लिए फ़ोन धीरे-धीरे हिलाएँ", "AR ప్రారంభించడానికి ఫోన్‌ను నెమ్మదిగా కదపండి");
            Add("Install Google Play Services for AR", "Google Play Services for AR install pannunga", "Google Play Services for AR-ஐ நிறுவுங்கள்", "Google Play Services for AR इंस्टॉल करें", "Google Play Services for AR‌ను ఇన్‌స్టాల్ చేయండి");
            Add("Sweep the floor slowly to place route", "Route place aaga floor-a medhuva scan pannunga", "வழியை அமைக்க தரையை மெதுவாக ஸ்கேன் செய்யுங்கள்", "रास्ता दिखाने के लिए फ़र्श को धीरे-धीरे स्कैन करें", "మార్గాన్ని చూపించడానికి నేలను నెమ్మదిగా స్కాన్ చేయండి");
            Add("AR tracking · route placed", "AR tracking · route ready", "AR கண்காணிப்பு · வழி அமைக்கப்பட்டது", "AR ट्रैकिंग · रास्ता तैयार", "AR ట్రాకింగ్ · మార్గం సిద్ధం");
            Add("Route may have changed · check your map", "Route maarirukkalaam · map paarunga", "வழி மாறியிருக்கலாம் · வரைபடத்தைப் பாருங்கள்", "रास्ता बदल सकता है · नक्शा देखें", "మార్గం మారి ఉండవచ్చు · మ్యాప్ చూడండి");
            Add("ARCore is taking too long. Check its installation and camera permission.", "ARCore romba neram edukkudhu. Install-um camera permission-um check pannunga.", "ARCore தொடங்க அதிக நேரமாகிறது. நிறுவல் மற்றும் கேமரா அனுமதியைச் சரிபார்க்கவும்.", "ARCore शुरू होने में समय लग रहा है। इंस्टॉलेशन और कैमरा अनुमति जाँचें।", "ARCore ప్రారంభానికి ఎక్కువ సమయం పడుతోంది. ఇన్‌స్టాలేషన్, కెమెరా అనుమతిని తనిఖీ చేయండి.");
            Add("ARCore is unavailable. Check camera permission and Google Play Services for AR.", "ARCore available illa. Camera permission-um Google Play Services for AR-um check pannunga.", "ARCore கிடைக்கவில்லை. கேமரா அனுமதி மற்றும் Google Play Services for AR-ஐச் சரிபார்க்கவும்.", "ARCore उपलब्ध नहीं है। कैमरा अनुमति और Google Play Services for AR जाँचें।", "ARCore అందుబాటులో లేదు. కెమెరా అనుమతి, Google Play Services for AR‌ను తనిఖీ చేయండి.");
            Add("Start navigation to a room or lab before placing 3D route arrows.", "3D route arrow place panna munnaadi room illa lab-ku navigation start pannunga.", "3D வழி அம்புகளை அமைப்பதற்கு முன் அறை அல்லது ஆய்வகத்திற்கான வழிகாட்டலைத் தொடங்குங்கள்.", "3D रास्ते के तीर दिखाने से पहले कमरे या लैब के लिए नेविगेशन शुरू करें।", "3D మార్గ బాణాలను చూపించే ముందు గది లేదా ల్యాబ్‌కు నావిగేషన్ ప్రారంభించండి.");
            Add("The route starts on another floor. Re-select your current floor and start landmark.", "Route vera floor-la start aagudhu. Current floor-um start landmark-um select pannunga.", "வழி வேறு தளத்தில் தொடங்குகிறது. தற்போதைய தளத்தையும் தொடக்க இடத்தையும் மீண்டும் தேர்ந்தெடுக்கவும்.", "रास्ता दूसरे फ़्लोर से शुरू होता है। अपना मौजूदा फ़्लोर और शुरुआती जगह फिर चुनें।", "మార్గం మరో ఫ్లోర్‌లో ప్రారంభమవుతోంది. ప్రస్తుత ఫ్లోర్, ప్రారంభ స్థానాన్ని మళ్లీ ఎంచుకోండి.");
            Add("Vecna shifted the route", "Vecna route-a maathittaar", "Vecna வழியை மாற்றிவிட்டார்", "Vecna ने रास्ता बदल दिया", "Vecna మార్గాన్ని మార్చాడు");
            Add("Check your route alignment", "Route correct-a irukka check pannunga", "வழி சரியாக உள்ளதா எனச் சரிபார்க்கவும்", "रास्ते की दिशा जाँचें", "మార్గం సరైన దిశలో ఉందో చూడండి");
            Add("Vecna’s signal changed. Check the floor map and nearby signs; reset your start point if needed.", "Vecna signal maariduchu. Floor map-um sign-um paarthu, thevai-na start point maathunga.", "Vecna-வின் சிக்னல் மாறியுள்ளது. தள வரைபடம் மற்றும் பலகைகளைப் பார்த்து, தேவைப்பட்டால் தொடக்க இடத்தை மாற்றுங்கள்.", "Vecna का सिग्नल बदल गया। फ़्लोर नक्शा और पास के संकेत देखें; ज़रूरत हो तो शुरुआती जगह बदलें।", "Vecna సిగ్నల్ మారింది. ఫ్లోర్ మ్యాప్, దగ్గరలోని సూచికలను చూసి, అవసరమైతే ప్రారంభ స్థానాన్ని మార్చండి.");
            Add("AR movement suggests you may be off route. Check the map and signs; alignment may be approximate.", "AR movement route vittu poyirukkalaam-nu kaattudhu. Map-um signs-um check pannunga; alignment approximate-a irukkalaam.", "AR இயக்கம் வழியிலிருந்து விலகியிருக்கலாம் எனக் காட்டுகிறது. வரைபடம் மற்றும் பலகைகளைப் பாருங்கள்; சீரமைப்பு தோராயமாக இருக்கலாம்.", "AR गतिविधि से लगता है कि आप रास्ते से हटे हो सकते हैं। नक्शा और संकेत देखें; दिशा अनुमानित हो सकती है।", "AR కదలిక మీరు మార్గం తప్పి ఉండవచ్చని సూచిస్తోంది. మ్యాప్, సూచికలను చూడండి; అమరిక సుమారుగా ఉండవచ్చు.");
            Add("Dismiss", "Close pannunga", "மூடுங்கள்", "बंद करें", "మూసివేయండి");
            Add("The route signal shifted. Check the map and choose a landmark you can see.", "Route signal maariduchu. Map paarthu kannukku theriyura landmark select pannunga.", "வழிச் சிக்னல் மாறியுள்ளது. வரைபடத்தைப் பார்த்து, தெரியும் அடையாள இடத்தைத் தேர்ந்தெடுக்கவும்.", "रास्ते का सिग्नल बदल गया। नक्शा देखें और दिखाई देने वाली जगह चुनें।", "మార్గ సంకేతం మారింది. మ్యాప్ చూసి కనిపిస్తున్న గుర్తింపు స్థానాన్ని ఎంచుకోండి.");
            Add("Dustin · subjects on this floor", "Dustin · indha floor subjects", "டஸ்டின் · இந்தத் தளப் பாடங்கள்", "डस्टिन · इस फ़्लोर के विषय", "డస్టిన్ · ఈ ఫ్లోర్ విషయాలు");
            Add("Navigate to class", "Class-ku vazhi", "வகுப்பிற்குச் செல்லும் வழி", "कक्षा तक रास्ता", "తరగతికి దారి");
            Add("Start AR Navigation", "AR vazhikaattalai thodangu", "AR வழிகாட்டலைத் தொடங்கவும்", "AR नेविगेशन शुरू करें", "AR నావిగేషన్ ప్రారంభించండి");
            Add("Fastest", "Vegamaana", "வேகமான", "सबसे तेज़", "అత్యంత వేగంగా");
            Add("Step-free", "Steps illadha route", "படிகள் இல்லாத வழி", "सीढ़ी-मुक्त", "మెట్లు లేని మార్గం");
            Add("Route map", "Route map", "வழி வரைபடம்", "रास्ते का नक्शा", "మార్గ పటం");
            Add("Destination", "Destination", "சேருமிடம்", "गंतव्य", "గమ్యస్థానం");
            Add("Start point", "Starting place", "தொடக்க இடம்", "शुरुआती जगह", "ప్రారంభ స్థలం");
            Add("Change", "Maathunga", "மாற்றவும்", "बदलें", "మార్చండి");
            Add("Issue report & feedback", "Issue report, feedback", "சிக்கல் அறிக்கை மற்றும் கருத்து", "समस्या रिपोर्ट और सुझाव", "సమస్య నివేదిక మరియు అభిప్రాయం");
            Add("Help & Support", "Help and support", "உதவி மற்றும் ஆதரவு", "सहायता और समर्थन", "సహాయం మరియు మద్దతు");
            Add("Choose language", "Language select pannunga", "மொழியைத் தேர்ந்தெடுக்கவும்", "भाषा चुनें", "భాష ఎంచుకోండి");
            Add("Choose your guide", "Guide select pannunga", "வழிகாட்டியைத் தேர்ந்தெடுக்கவும்", "अपना गाइड चुनें", "మీ గైడ్‌ను ఎంచుకోండి");
            Add("Continue straight", "Straight-a ponga", "நேராகச் செல்லுங்கள்", "सीधे चलते रहें", "నేరుగా కొనసాగండి");
            Add("Turn left", "Left thirumbunga", "இடதுபுறம் திரும்புங்கள்", "बाएँ मुड़ें", "ఎడమవైపు తిరగండి");
            Add("Turn right", "Right thirumbunga", "வலதுபுறம் திரும்புங்கள்", "दाएँ मुड़ें", "కుడివైపు తిరగండి");
            Add("Take the stairs up", "Steps-la mela ponga", "படிக்கட்டில் மேலே செல்லுங்கள்", "सीढ़ियों से ऊपर जाएँ", "మెట్ల ద్వారా పైకి వెళ్లండి");
            Add("Take the stairs down", "Steps-la keezha ponga", "படிக்கட்டில் கீழே செல்லுங்கள்", "सीढ़ियों से नीचे जाएँ", "మెట్ల ద్వారా కిందికి వెళ్లండి");
            Add("Take the lift up", "Lift-la mela ponga", "மின்தூக்கியில் மேலே செல்லுங்கள்", "लिफ़्ट से ऊपर जाएँ", "లిఫ్ట్‌లో పైకి వెళ్లండి");
            Add("Take the lift down", "Lift-la keezha ponga", "மின்தூக்கியில் கீழே செல்லுங்கள்", "लिफ़्ट से नीचे जाएँ", "లిఫ్ట్‌లో కిందికి వెళ్లండి");
            // Core screens: keep these short labels translated so language selection is
            // immediately visible throughout the app, not only in AR instructions.
            Add("Dark mode", "Dark mode", "இருண்ட பயன்முறை", "डार्क मोड", "డార్క్ మోడ్");
            Add("Switch between the dark and light theme", "Dark, light theme maathunga", "இருண்ட மற்றும் ஒளி தோற்றத்தை மாற்றவும்", "डार्क और लाइट थीम बदलें", "డార్క్, లైట్ థీమ్ మార్చండి");
            Add("Navigation", "Vazhi", "வழிகாட்டல்", "नेविगेशन", "నావిగేషన్");
            Add("Prefer step-free routes", "Steps illaadha route prefer pannunga", "படிகள் இல்லாத வழியை விரும்பு", "सीढ़ी-मुक्त रास्ता चुनें", "మెట్లు లేని మార్గానికి ప్రాధాన్యత");
            Add("Use lifts instead of stairs when planning routes", "Route plan pannumbodhu steps-ku badhila lift use pannunga", "வழி திட்டமிடும்போது படிகளுக்குப் பதிலாக மின்தூக்கியைப் பயன்படுத்தவும்", "रास्ता बनाते समय सीढ़ियों की जगह लिफ़्ट लें", "మార్గాన్ని ప్లాన్ చేసేప్పుడు మెట్లకు బదులు లిఫ్ట్ వాడండి");
            Add("Directions on camera screen", "Camera screen-la directions", "கேமரா திரையில் வழிகாட்டல்", "कैमरा स्क्रीन पर दिशा-निर्देश", "కెమెరా స్క్రీన్‌లో దిశలు");
            Add("Show turn-by-turn text over the live camera", "Live camera mela turn directions kaattunga", "நேரடி கேமராவில் திருப்ப வழிகாட்டலைக் காட்டவும்", "लाइव कैमरे पर मोड़ के निर्देश दिखाएँ", "లైవ్ కెమెరాపై మలుపు దిశలను చూపండి");
            Add("Language & guides", "Language and guides", "மொழி மற்றும் வழிகாட்டிகள்", "भाषा और गाइड", "భాష మరియు గైడ్‌లు");
            Add("Language", "Language", "மொழி", "भाषा", "భాష");
            Add("Guide voice", "Guide voice", "வழிகாட்டியின் குரல்", "गाइड की आवाज़", "గైడ్ వాయిస్");
            Add("Spoken directions", "Pesum directions", "குரல் வழிகாட்டல்", "बोले गए निर्देश", "మాట్లాడే దిశానిర్దేశాలు");
            Add("Speak each route step in the selected language", "Select panna language-la route steps pesum", "தேர்ந்தெடுத்த மொழியில் ஒவ்வொரு வழிப் படியையும் பேசும்", "चुनी हुई भाषा में हर रास्ते का निर्देश बोलें", "ఎంచుకున్న భాషలో మార్గంలోని ప్రతి దశను చెబుతుంది");
            Add("Student character", "Student character", "மாணவர் கதாபாத்திரம்", "छात्र का किरदार", "విద్యార్థి పాత్ర");
            Add("Stranger Things experience", "Stranger Things experience", "Stranger Things அனுபவம்", "Stranger Things अनुभव", "Stranger Things అనుభవం");
            Add("Upside Down wrong-turn effect", "Wrong turn spooky effect", "தவறான வழிக்கான அமானுஷ்ய விளைவு", "गलत मोड़ का डरावना प्रभाव", "తప్పు మలుపు భయానక ప్రభావం");
            Add("Feedback", "Feedback", "கருத்து", "प्रतिक्रिया", "అభిప్రాయం");
            Add("Vibration", "Vibration", "அதிர்வு", "कंपन", "వైబ్రేషన్");
            Add("Support", "Support", "ஆதரவு", "सहायता", "మద్దతు");
            Add("About SCAD NAV", "SCAD NAV pathi", "SCAD NAV பற்றி", "SCAD NAV के बारे में", "SCAD NAV గురించి");
            Add("Privacy", "Privacy", "தனியுரிமை", "गोपनीयता", "గోప్యత");
            Add("Start navigation", "Navigation thodangu", "வழிகாட்டலைத் தொடங்கு", "नेविगेशन शुरू करें", "నావిగేషన్ ప్రారంభించండి");
            Add("Browse by category", "Category padi paarunga", "வகை வாரியாகப் பார்க்கவும்", "श्रेणी के अनुसार देखें", "వర్గం వారీగా చూడండి");
            Add("See all", "Ellathayum paarunga", "அனைத்தையும் காண்க", "सभी देखें", "అన్నీ చూడండి");
            Add("Popular destinations", "Popular destinations", "பிரபலமான இடங்கள்", "लोकप्रिय स्थान", "ప్రసిద్ధ గమ్యస్థానాలు");
            Add("Recent destinations", "Recent destinations", "சமீபத்திய இடங்கள்", "हाल के स्थान", "ఇటీవల చూసిన గమ్యస్థానాలు");
            Add("Places you navigate to will appear here.", "Neenga pona places inga theriyum.", "நீங்கள் சென்ற இடங்கள் இங்கே தோன்றும்.", "आप जिन जगहों पर जाएँगे वे यहाँ दिखेंगी।", "మీరు వెళ్లిన ప్రదేశాలు ఇక్కడ కనిపిస్తాయి.");
            Add("Search rooms, labs, departments…", "Room, lab, department thedu…", "அறை, ஆய்வகம், துறையைத் தேடுங்கள்…", "कमरे, लैब, विभाग खोजें…", "గది, ల్యాబ్, విభాగం వెతకండి…");
            Add("Favorites", "Viruppangal", "விருப்பங்கள்", "पसंदीदा", "ఇష్టమైనవి");
            Add("History", "Varalaru", "வரலாறு", "इतिहास", "చరిత్ర");
            Add("Map", "Map", "வரைபடம்", "नक्शा", "మ్యాప్");
            Add("AR View", "AR view", "AR காட்சி", "AR दृश्य", "AR వీక్షణ");
            Add("Shortest", "Short route", "குறுகிய வழி", "सबसे छोटा", "అతి చిన్న మార్గం");
            Add("Neutral", "Normal pace", "சாதாரண நடை", "सामान्य गति", "సాధారణ వేగం");
            Add("Slow", "Medhuvaana", "மெதுவான நடை", "धीमी गति", "నెమ్మదిగా");
            Add("Route options", "Route options", "வழி விருப்பங்கள்", "रास्ते के विकल्प", "మార్గ ఎంపికలు");
            Add("View on Map", "Map-la paarunga", "வரைபடத்தில் காண்க", "नक्शे पर देखें", "మ్యాప్‌లో చూడండి");
            Add("Choose a walking pace", "Nadakkum speed select pannunga", "நடக்கும் வேகத்தைத் தேர்ந்தெடுக்கவும்", "चलने की गति चुनें", "నడక వేగాన్ని ఎంచుకోండి");
            Add("Fastest", "Vegamaana", "வேகமான", "सबसे तेज़", "అత్యంత వేగంగా");
            Add("Unavailable", "Available illa", "கிடைக்கவில்லை", "उपलब्ध नहीं", "అందుబాటులో లేదు");
            Add("Navigation complete", "Navigation mudinjadhu", "வழிகாட்டல் முடிந்தது", "नेविगेशन पूरा हुआ", "నావిగేషన్ పూర్తయింది");
            Add("Back to Home", "Home-ku thirumbu", "முகப்புக்குத் திரும்பு", "होम पर वापस जाएँ", "హోమ్‌కు తిరిగి వెళ్లండి");
            Add("Retry", "Marubadi try pannunga", "மீண்டும் முயற்சிக்கவும்", "फिर से कोशिश करें", "మళ్లీ ప్రయత్నించండి");
            Add("Next", "Aduthu", "அடுத்து", "आगे", "తదుపరి");
            Add("Skip", "Skip pannunga", "தவிர்க்கவும்", "छोड़ें", "దాటవేయి");
            Add("Choose language", "Language select pannunga", "மொழியைத் தேர்ந்தெடுக்கவும்", "भाषा चुनें", "భాష ఎంచుకోండి");
            Add("Language saved", "Language save aachu", "மொழி சேமிக்கப்பட்டது", "भाषा सहेजी गई", "భాష సేవ్ చేయబడింది");
            Add("MIKE · WEEKLY TIMETABLE", "MIKE · WEEKLY TIMETABLE", "மைக் · வார வகுப்பு அட்டவணை", "माइक · साप्ताहिक समय-सारणी", "మైక్ · వారపు టైమ్‌టేబుల్");
            Add("Same schedule Monday to Friday for", "Monday to Friday same schedule", "திங்கள் முதல் வெள்ளி வரை ஒரே அட்டவணை", "सोमवार से शुक्रवार तक वही समय-सारणी", "సోమవారం నుండి శుక్రవారం వరకు ఇదే షెడ్యూల్");
            Add("This timetable period has ended. Ask the department for an updated schedule.", "Timetable period mudindhadhu. Pudhu schedule-ku department-a kelunga.", "இந்த அட்டவணைக் காலம் முடிந்தது. புதிய அட்டவணைக்கு துறையைத் தொடர்புகொள்ளவும்.", "यह समय-सारणी अवधि समाप्त हो गई है। नई समय-सारणी के लिए विभाग से पूछें।", "ఈ టైమ్‌టేబుల్ గడువు ముగిసింది. కొత్త షెడ్యూల్ కోసం విభాగాన్ని అడగండి.");
            Add("No Mike timetable periods are assigned to this floor. The directory below still shows the subjects assigned to its rooms and labs.", "Indha floor-ku Mike timetable illa. Keela room, lab subjects irukkum.", "இந்தத் தளத்திற்கு மைக்கின் வகுப்பு அட்டவணை இல்லை. கீழே அறை மற்றும் ஆய்வகப் பாடங்கள் உள்ளன.", "इस फ़्लोर के लिए माइक की समय-सारणी नहीं है। नीचे कमरों और लैब के विषय दिखेंगे।", "ఈ ఫ్లోర్‌కు మైక్ టైమ్‌టేబుల్ లేదు. కింద గదులు, ల్యాబ్‌ల సబ్జెక్టులు ఉంటాయి.");
            Add("Ground Floor", "Ground floor", "தரைத் தளம்", "भूतल", "గ్రౌండ్ ఫ్లోర్");
            Add("First Floor", "First floor", "முதல் தளம்", "पहली मंज़िल", "మొదటి అంతస్తు");
            Add("Second Floor", "Second floor", "இரண்டாம் தளம்", "दूसरी मंज़िल", "రెండవ అంతస్తు");
            Add("Third Floor", "Third floor", "மூன்றாம் தளம்", "तीसरी मंज़िल", "మూడవ అంతస్తు");
            Add("Fourth Floor", "Fourth floor", "நான்காம் தளம்", "चौथी मंज़िल", "నాలుగవ అంతస్తు");
            Add("Fifth Floor", "Fifth floor", "ஐந்தாம் தளம்", "पाँचवीं मंज़िल", "ఐదవ అంతస్తు");
            Add("Ground", "Ground", "தரைத் தளம்", "भूतल", "గ్రౌండ్ ఫ్లోర్");
            Add("Room & lab subject directory", "Room, lab subject list", "அறை மற்றும் ஆய்வகப் பாடப் பட்டியல்", "कमरे और लैब के विषय", "గది మరియు ల్యాబ్ విషయాల జాబితా");
            Add("Classes on", "Indha floor-la classes", "இந்தத் தள வகுப்புகள்", "इस फ़्लोर की कक्षाएँ", "ఈ ఫ్లోర్ తరగతులు");
            Add("Report type", "Report type", "அறிக்கை வகை", "रिपोर्ट का प्रकार", "నివేదిక రకం");
            Add("Your message", "Unga message", "உங்கள் செய்தி", "आपका संदेश", "మీ సందేశం");
            Add("Help improve SCAD NAV", "SCAD NAV improve panna help pannunga", "SCAD NAV-ஐ மேம்படுத்த உதவுங்கள்", "SCAD NAV को बेहतर बनाने में मदद करें", "SCAD NAV మెరుగుపరచడంలో సహాయం చేయండి");
            Add("Describe a map issue, incorrect destination, navigation problem, or suggestion.", "Map issue, thappaana destination, navigation problem illa suggestion-a sollunga.", "வரைபடப் பிழை, தவறான இடம், வழிகாட்டல் சிக்கல் அல்லது பரிந்துரையை எழுதுங்கள்.", "नक्शे की समस्या, गलत जगह, नेविगेशन की दिक्कत या सुझाव बताएँ।", "మ్యాప్ సమస్య, తప్పు గమ్యం, నావిగేషన్ ఇబ్బంది లేదా సూచనను రాయండి.");
            Add("Report type", "Report type", "அறிக்கை வகை", "रिपोर्ट का प्रकार", "నివేదిక రకం");
            Add("Tell us what happened…", "Enna nadandhuchu-nu sollunga…", "என்ன நடந்தது என்று சொல்லுங்கள்…", "क्या हुआ, हमें बताएँ…", "ఏం జరిగిందో చెప్పండి…");
            Add("Save report on this device", "Indha device-la report save pannunga", "இந்தச் சாதனத்தில் அறிக்கையைச் சேமிக்கவும்", "इस डिवाइस पर रिपोर्ट सहेजें", "ఈ పరికరంలో నివేదికను సేవ్ చేయండి");
            Add("Reports stay on this device until you choose Share by email. The app does not send them to a server.", "Email-la share pannura varaikkum report indha device-la mattum irukkum.", "மின்னஞ்சலில் பகிரும் வரை அறிக்கை இந்தச் சாதனத்தில் மட்டுமே இருக்கும். சேவையகத்திற்கு அனுப்பப்படாது.", "ईमेल से साझा करने तक रिपोर्ट इसी डिवाइस पर रहेगी। ऐप इसे सर्वर पर नहीं भेजता।", "ఈమెయిల్‌లో పంచుకునే వరకు నివేదిక ఈ పరికరంలోనే ఉంటుంది. యాప్ సర్వర్‌కు పంపదు.");
            Add("Wrong or missing location", "Wrong/missing location", "தவறான அல்லது காணாத இடம்", "गलत या गुम जगह", "తప్పు లేదా లేని ప్రదేశం");
            Add("Incorrect route", "Wrong route", "தவறான வழி", "गलत रास्ता", "తప్పు మార్గం");
            Add("Accessibility issue", "Accessibility issue", "அணுகல் வசதி சிக்கல்", "सुगम्यता की समस्या", "అందుబాటు సమస్య");
            Add("App problem", "App problem", "செயலி சிக்கல்", "ऐप की समस्या", "యాప్ సమస్య");
            Add("Suggestion", "Suggestion", "பரிந்துரை", "सुझाव", "సూచన");
            Add("Add a short description first", "Mudhal-la konjam detail sollunga", "முதலில் சுருக்கமாக விவரிக்கவும்", "पहले थोड़ा विवरण लिखें", "ముందుగా చిన్న వివరణ రాయండి");
            Add("Report saved", "Report save aachu", "அறிக்கை சேமிக்கப்பட்டது", "रिपोर्ट सहेजी गई", "నివేదిక సేవ్ చేయబడింది");
            Add("Your report is saved on this device. You can share it using your email app.", "Report indha device-la save aachu. Email app-la share pannalaam.", "அறிக்கை இந்தச் சாதனத்தில் சேமிக்கப்பட்டது. மின்னஞ்சல் செயலி மூலம் பகிரலாம்.", "आपकी रिपोर्ट इस डिवाइस पर सहेजी गई है। इसे ईमेल ऐप से साझा कर सकते हैं।", "మీ నివేదిక ఈ పరికరంలో సేవ్ అయింది. ఈమెయిల్ యాప్‌తో పంచుకోవచ్చు.");
            Add("Share by email", "Email-la share pannunga", "மின்னஞ்சலில் பகிரவும்", "ईमेल से साझा करें", "ఈమెయిల్‌లో పంచుకోండి");
            Add("Destination not found", "Destination kidaikkala", "இடம் கிடைக்கவில்லை", "जगह नहीं मिली", "గమ్యం కనిపించలేదు");
            Add("This place is no longer in the SCAD NAV directory.", "Indha idam SCAD NAV list-la illa.", "இந்த இடம் இனி SCAD NAV பட்டியலில் இல்லை.", "यह जगह अब SCAD NAV सूची में नहीं है।", "ఈ ప్రదేశం ఇకపై SCAD NAV జాబితాలో లేదు.");
            Add("Room number", "Room number", "அறை எண்", "कमरे का नंबर", "గది సంఖ్య");
            Add("Department", "Department", "துறை", "विभाग", "విభాగం");
            Add("Building", "Building", "கட்டிடம்", "इमारत", "భవనం");
            Add("About", "About", "பற்றி", "जानकारी", "గురించి");
            Add("No description available yet.", "Description innum illa.", "விளக்கம் இன்னும் இல்லை.", "अभी विवरण उपलब्ध नहीं है।", "వివరణ ఇంకా అందుబాటులో లేదు.");
            Add("From", "From", "இருந்து", "यहाँ से", "నుండి");
            Add("Route unavailable.", "Route available illa.", "வழி கிடைக்கவில்லை.", "रास्ता उपलब्ध नहीं है।", "మార్గం అందుబాటులో లేదు.");
            Add("Scan a checkpoint QR", "Checkpoint QR scan pannunga", "சோதனை இட QR-ஐ ஸ்கேன் செய்யவும்", "चेकपॉइंट QR स्कैन करें", "చెక్‌పాయింట్ QR స్కాన్ చేయండి");
            Add("Scan a campus checkpoint or room code to set your start point or open its destination.", "Start point set panna illa destination open panna checkpoint/room QR scan pannunga.", "தொடக்க இடத்தை அமைக்க அல்லது இலக்கைத் திறக்க வளாகச் சோதனை இடம் அல்லது அறைக் குறியீட்டை ஸ்கேன் செய்யவும்.", "शुरुआती जगह सेट करने या गंतव्य खोलने के लिए कैंपस चेकपॉइंट या कमरे का QR स्कैन करें।", "ప్రారంభ స్థానాన్ని సెట్ చేయడానికి లేదా గమ్యాన్ని తెరవడానికి క్యాంపస్ చెక్‌పాయింట్ లేదా గది QR స్కాన్ చేయండి.");
            Add("Start QR scanner", "QR scanner start pannunga", "QR ஸ்கேனரைத் தொடங்கவும்", "QR स्कैनर शुरू करें", "QR స్కానర్ ప్రారంభించండి");
            Add("Choose start point manually", "Start point-a manual-a select pannunga", "தொடக்க இடத்தை கைமுறையாகத் தேர்ந்தெடுக்கவும்", "शुरुआती जगह मैन्युअल रूप से चुनें", "ప్రారంభ స్థానాన్ని చేతితో ఎంచుకోండి");
            Add("Checkpoint labels should encode SCADNAV:<startPointId>. Scanning is handled by Google Play services on supported Android devices.", "Checkpoint QR-la SCADNAV start ID irukkanum. Supported Android phone-la Google Play services scan pannum.", "சோதனை இட QR-ல் SCADNAV:<startPointId> இருக்க வேண்டும். ஆதரவு உள்ள Android சாதனங்களில் Google Play சேவைகள் ஸ்கேன் செய்யும்.", "चेकपॉइंट QR में SCADNAV:<startPointId> होना चाहिए। समर्थित Android डिवाइस पर Google Play सेवाएँ स्कैन करेंगी।", "చెక్‌పాయింట్ QRలో SCADNAV:<startPointId> ఉండాలి. మద్దతు ఉన్న Androidలో Google Play సేవలు స్కాన్ చేస్తాయి.");
            Add("Fast", "Vegam", "வேகம்", "तेज़", "వేగంగా");
            Add("Slow", "Medhuvaaga", "மெதுவாக", "धीमा", "నెమ్మదిగా");
            Add("Route options", "Route options", "வழி விருப்பங்கள்", "रास्ते के विकल्प", "మార్గ ఎంపికలు");

            // Core settings labels and Hopper assistant. These were previously left
            // in English even when a supported language was selected.
            Add("Appearance", "Appearance", "தோற்றம்", "दिखावट", "రూపం");
            Add("Navigation", "Navigation", "வழிகாட்டல்", "नेविगेशन", "నావిగేషన్");
            Add("Language & guides", "Language and guides", "மொழி மற்றும் வழிகாட்டிகள்", "भाषा और गाइड", "భాష మరియు గైడ్‌లు");
            Add("Stranger Things experience", "Stranger Things experience", "Stranger Things அனுபவம்", "Stranger Things अनुभव", "Stranger Things అనుభవం");
            Add("Feedback", "Feedback", "கருத்து", "प्रतिक्रिया", "అభిప్రాయం");
            Add("Support", "Support", "ஆதரவு", "सहायता", "మద్దతు");
            Add("Dark mode", "Dark mode", "இருண்ட பயன்முறை", "डार्क मोड", "డార్క్ మోడ్");
            Add("Switch between the dark and light theme", "Dark/light theme maathunga", "இருண்ட மற்றும் ஒளி தோற்றத்தை மாற்றவும்", "डार्क और लाइट थीम बदलें", "డార్క్, లైట్ థీమ్ మార్చండి");
            Add("Language", "Language", "மொழி", "भाषा", "భాష");
            Add("Guide voice", "Guide voice", "வழிகாட்டி குரல்", "गाइड की आवाज़", "గైడ్ వాయిస్");
            Add("Spoken directions", "Spoken directions", "வாய்வழி வழிமுறைகள்", "बोले गए निर्देश", "మాట్లాడే దిశానిర్దేశాలు");
            Add("Speak each route step in the selected language", "Selected language-la route steps pesum", "தேர்ந்தெடுத்த மொழியில் வழிமுறைகளைச் சொல்லும்", "चुनी हुई भाषा में हर रास्ते का निर्देश बोलेगा", "ఎంచుకున్న భాషలో మార్గ సూచనలు చెబుతుంది");
            Add("Choose language", "Language select pannunga", "மொழியைத் தேர்ந்தெடுக்கவும்", "भाषा चुनें", "భాష ఎంచుకోండి");
            Add("English is the default. Changes save automatically.", "Default English. Changes auto-save aagum.", "இயல்புநிலை ஆங்கிலம். மாற்றங்கள் தானாகச் சேமிக்கப்படும்.", "डिफ़ॉल्ट अंग्रेज़ी है। बदलाव अपने आप सहेजे जाते हैं।", "డిఫాల్ట్ ఇంగ్లీష్. మార్పులు ఆటోమేటిక్‌గా సేవ్ అవుతాయి.");
            Add("Hopper · Campus Assistant", "Hopper · Campus Assistant", "ஹாப்பர் · வளாக உதவியாளர்", "हॉपर · कैंपस सहायक", "హాపర్ · క్యాంపస్ సహాయకుడు");
            Add("Offline help for rooms, classes and routes", "Rooms, classes, routes-ku offline help", "அறைகள், வகுப்புகள், வழிகளுக்கான இணையமற்ற உதவி", "कमरे, कक्षाएँ और रास्तों के लिए ऑफ़लाइन मदद", "గదులు, తరగతులు, మార్గాల కోసం ఆఫ్‌లైన్ సహాయం");
            Add("Ask Hopper about campus…", "Campus pathi Hopper-kitta kelunga…", "வளாகம் பற்றி ஹாப்பரிடம் கேளுங்கள்…", "कैंपस के बारे में हॉपर से पूछें…", "క్యాంపస్ గురించి హాపర్‌ను అడగండి…");
            Add("Hey! I’m Hopper. Ask me to find a room or lab, check a floor’s subjects, or look up Mike’s timetable.", "Hey! Naan Hopper. Room/lab thedunga, floor subjects paarunga, illa Mike timetable kelunga.", "வணக்கம்! நான் ஹாப்பர். அறை அல்லது ஆய்வகத்தைத் தேடவும், தளப் பாடங்களைப் பார்க்கவும், மைக்கின் அட்டவணையை அறியவும் என்னைக் கேளுங்கள்.", "नमस्ते! मैं हॉपर हूँ। कमरा या लैब खोजने, फ़्लोर के विषय देखने या माइक की समय-सारणी पूछने के लिए कहें।", "హాయ్! నేను హాపర్. గది లేదా ల్యాబ్ వెతకడానికి, ఫ్లోర్ విషయాలు చూడడానికి, మైక్ టైమ్‌టేబుల్ అడగడానికి నన్ను అడగండి.");
            Add("Find Lab 206", "Lab 206 thedu", "Lab 206-ஐத் தேடு", "Lab 206 खोजें", "Lab 206 వెతకండి");
            Add("What classes are today?", "Innaikku enna classes?", "இன்று என்ன வகுப்புகள்?", "आज कौन-सी कक्षाएँ हैं?", "ఈరోజు ఏ తరగతులు ఉన్నాయి?");
            Add("Where is the women restroom?", "Women restroom enga irukku?", "பெண்கள் கழிப்பறை எங்கே?", "महिला शौचालय कहाँ है?", "మహిళల మరుగుదొడ్డి ఎక్కడ ఉంది?");
            Add("Show Room 001", "Room 001 kaattu", "Room 001-ஐக் காட்டு", "Room 001 दिखाएँ", "Room 001 చూపించండి");
            Add("Send", "Anuppu", "அனுப்பு", "भेजें", "పంపండి");
            Add("Here are the closest campus matches:", "Idho campus-la pakkathula irukkura matches:", "வளாகத்தில் அருகிலுள்ள பொருத்தங்கள் இங்கே:", "कैंपस में सबसे नज़दीकी मिलान यहाँ हैं:", "క్యాంపస్‌లో దగ్గరగా సరిపోలినవి ఇవి:");
            Add("Mike’s weekday timetable is the same Monday to Friday:", "Mike weekday timetable Monday to Friday same:", "மைக் வார அட்டவணை திங்கள் முதல் வெள்ளி வரை ஒரே மாதிரி:", "माइक की समय-सारणी सोमवार से शुक्रवार तक समान है:", "మైక్ వారపు టైమ్‌టేబుల్ సోమవారం నుంచి శుక్రవారం వరకు ఒకటే:");
            Add("Mike’s timetable period has ended. You can still browse the room and lab subject directory from the Schedule screen.", "Mike timetable time mudinjiduchu. Schedule screen-la room/lab subjects paarkalaam.", "மைக் அட்டவணை நேரம் முடிந்துவிட்டது. அட்டவணைத் திரையில் அறை மற்றும் ஆய்வகப் பாடங்களைப் பார்க்கலாம்.", "माइक की समय-सारणी का समय समाप्त हो गया। शेड्यूल स्क्रीन पर कमरे और लैब के विषय देख सकते हैं।", "మైక్ టైమ్‌టేబుల్ సమయం ముగిసింది. షెడ్యూల్ స్క్రీన్‌లో గది, ల్యాబ్ విషయాలు చూడవచ్చు.");
            Add("Open timetable & floor board", "Timetable/floor board open pannunga", "அட்டவணை மற்றும் தளப் பலகையைத் திறக்கவும்", "समय-सारणी और फ़्लोर बोर्ड खोलें", "టైమ్‌టేబుల్, ఫ్లోర్ బోర్డ్ తెరవండి");
            Add("I can show the subjects and room numbers assigned to a floor. Open the floor board and choose Ground Floor or Floors 1–5.", "Oru floor subjects, room numbers kaatta mudiyum. Floor board open panni Ground Floor illa Floor 1–5 select pannunga.", "ஒரு தளத்திற்கான பாடங்களையும் அறை எண்களையும் காட்ட முடியும். தளப் பலகையைத் திறந்து தரைத்தளம் அல்லது 1–5 தளங்களைத் தேர்ந்தெடுக்கவும்.", "मैं किसी फ़्लोर के विषय और कमरे के नंबर दिखा सकता हूँ। फ़्लोर बोर्ड खोलकर ग्राउंड फ़्लोर या 1–5 चुनें।", "ఒక ఫ్లోర్‌కు కేటాయించిన విషయాలు, గది నంబర్లు చూపగలను. ఫ్లోర్ బోర్డ్ తెరిచి గ్రౌండ్ ఫ్లోర్ లేదా 1–5 ఎంచుకోండి.");
            Add("Open floor board", "Floor board open pannunga", "தளப் பலகையைத் திறக்கவும்", "फ़्लोर बोर्ड खोलें", "ఫ్లోర్ బోర్డ్ తెరవండి");
            Add("I couldn’t match that to the campus directory. Try a room number (like 001 or 206), a subject, a lab, a restroom, or ask for Mike’s timetable.", "Campus list-la adha kandupidikka mudiyala. Room number (001/206), subject, lab, restroom, illa Mike timetable try pannunga.", "வளாகப் பட்டியலில் அதைக் கண்டுபிடிக்க முடியவில்லை. அறை எண் (001 அல்லது 206), பாடம், ஆய்வகம், கழிப்பறை அல்லது மைக்கின் அட்டவணையைக் கேளுங்கள்.", "कैंपस सूची में यह नहीं मिला। कमरा नंबर (001 या 206), विषय, लैब, शौचालय या माइक की समय-सारणी पूछें।", "క్యాంపస్ జాబితాలో అది దొరకలేదు. గది నంబర్ (001 లేదా 206), విషయం, ల్యాబ్, మరుగుదొడ్డి లేదా మైక్ టైమ్‌టేబుల్ అడగండి.");
            Add("Open destination & route", "Destination/route open pannunga", "இலக்கு மற்றும் வழியைத் திறக்கவும்", "गंतव्य और रास्ता खोलें", "గమ్యం, మార్గం తెరవండి");
            Add("Ask Hopper AI", "Hopper AI-kitta kelunga", "ஹாப்பர் AI-யிடம் கேளுங்கள்", "हॉपर AI से पूछें", "హాపర్ AIని అడగండి");
            Add("Find rooms, labs, classes and routes", "Rooms, labs, classes, routes thedunga", "அறைகள், ஆய்வகங்கள், வகுப்புகள் மற்றும் வழிகளைத் தேடுங்கள்", "कमरे, लैब, कक्षाएँ और रास्ते खोजें", "గదులు, ల్యాబ్‌లు, తరగతులు, మార్గాలు వెతకండి");
            Add("Indoor floor map", "Indoor floor map", "உட்புற தள வரைபடம்", "इनडोर फ़्लोर नक्शा", "ఇండోర్ ఫ్లోర్ మ్యాప్");
            Add("Indoor positioning off · set your start manually", "Indoor position off · start point manual-a set pannunga", "உட்புற இருப்பிடம் முடக்கப்பட்டுள்ளது · தொடக்க இடத்தை கைமுறையாக அமைக்கவும்", "इनडोर स्थिति बंद · शुरुआती जगह मैन्युअल रूप से चुनें", "ఇండోర్ స్థానం ఆఫ్‌లో ఉంది · ప్రారంభ స్థానాన్ని చేతితో ఎంచుకోండి");
            Add("Places you navigate to will appear here.", "Neenga pogura places inga theriyum.", "நீங்கள் செல்லும் இடங்கள் இங்கே தோன்றும்.", "आप जिन जगहों पर जाएँगे, वे यहाँ दिखेंगी।", "మీరు వెళ్లే ప్రదేశాలు ఇక్కడ కనిపిస్తాయి.");
            Add("Find your way. Experience your campus.", "Ungal vazhiya kandupidichu campus-a explore pannunga.", "உங்கள் வழியைக் கண்டுபிடித்து வளாகத்தை அனுபவியுங்கள்.", "अपना रास्ता खोजें और कैंपस का अनुभव करें।", "మీ దారిని కనుగొని క్యాంపస్‌ను అనుభవించండి.");
            Add("Loading campus map…", "Campus map load aagudhu…", "வளாக வரைபடம் ஏற்றப்படுகிறது…", "कैंपस नक्शा लोड हो रहा है…", "క్యాంపస్ మ్యాప్ లోడ్ అవుతోంది…");
            Add("Starting AR tracking…", "AR tracking start aagudhu…", "AR கண்காணிப்பு தொடங்குகிறது…", "AR ट्रैकिंग शुरू हो रही है…", "AR ట్రాకింగ్ ప్రారంభమవుతోంది…");
            Add("Starting camera", "Camera start aagudhu", "கேமரா தொடங்குகிறது", "कैमरा शुरू हो रहा है", "కెమెరా ప్రారంభమవుతోంది");
            Add("Camera unavailable", "Camera available illa", "கேமரா கிடைக்கவில்லை", "कैमरा उपलब्ध नहीं है", "కెమెరా అందుబాటులో లేదు");
            Add("Starting from", "Starting place", "தொடங்கும் இடம்", "शुरुआती जगह", "ప్రారంభ స్థలం");
            Add("Turn-by-turn", "Turn directions", "திருப்ப வழிகாட்டல்", "मोड़-दर-मोड़ दिशा", "మలుపుల వారీ దిశలు");
            Add("Waiting for camera…", "Camera-kaga wait pannudhu…", "கேமராவுக்காகக் காத்திருக்கிறது…", "कैमरे की प्रतीक्षा हो रही है…", "కెమెరా కోసం వేచి ఉంది…");
            Add("Point your camera toward the entrance or staircase.", "Camera-va entrance illa staircase pakkam kaattunga.", "நுழைவாயில் அல்லது படிக்கட்டை நோக்கிக் கேமராவைக் காட்டுங்கள்.", "कैमरा प्रवेश द्वार या सीढ़ियों की ओर रखें।", "కెమెరాను ప్రవేశద్వారం లేదా మెట్ల వైపు చూపండి.");
            Add("We compare this view with frames from your campus videos. Keep the landmark in view for a moment.", "Indha view-a campus video frames-oda compare pannuvom. Landmark-a konja neram kaattunga.", "இந்தக் காட்சியை வளாக வீடியோ காட்சிகளுடன் ஒப்பிடுகிறோம். அடையாள இடத்தைச் சிறிது நேரம் கேமராவில் வைத்திருங்கள்.", "हम इस दृश्य की तुलना कैंपस वीडियो फ़्रेम से करते हैं। पहचान स्थल को कुछ देर कैमरे में रखें।", "ఈ దృశ్యాన్ని క్యాంపస్ వీడియో ఫ్రేమ్‌లతో పోలుస్తాం. గుర్తింపు ప్రదేశాన్ని కాసేపు కెమెరాలో ఉంచండి.");
            Add("Clear all", "Ellathayum clear pannunga", "அனைத்தையும் அழிக்கவும்", "सब हटाएँ", "అన్నీ తొలగించండి");
            Add("Navigation complete", "Navigation mudinjadhu", "வழிகாட்டல் முடிந்தது", "नेविगेशन पूरा हुआ", "నావిగేషన్ పూర్తయింది");
            Add("Describe a map issue, incorrect destination, navigation problem, or suggestion.", "Map issue, wrong destination, navigation problem illa suggestion-a sollunga.", "வரைபடச் சிக்கல், தவறான இலக்கு, வழிகாட்டல் பிரச்சினை அல்லது பரிந்துரையை விவரிக்கவும்.", "नक्शे की समस्या, गलत गंतव्य, नेविगेशन समस्या या सुझाव बताएँ।", "మ్యాప్ సమస్య, తప్పు గమ్యం, నావిగేషన్ సమస్య లేదా సూచనను వివరించండి.");
            Add("Tell us what happened…", "Enna nadandhuchu sollunga…", "என்ன நடந்தது என்று சொல்லுங்கள்…", "क्या हुआ, हमें बताएँ…", "ఏమి జరిగిందో చెప్పండి…");
            Add("This timetable period has ended. Ask the department for an updated schedule.", "Indha timetable period mudinjiduchu. Pudhu schedule-ku department-a kelunga.", "இந்த அட்டவணைக் காலம் முடிந்துவிட்டது. புதுப்பிக்கப்பட்ட அட்டவணைக்கு துறையைக் கேளுங்கள்.", "यह समय-सारणी अवधि समाप्त हो गई। नई समय-सारणी के लिए विभाग से पूछें।", "ఈ టైమ్‌టేబుల్ కాలం ముగిసింది. కొత్త షెడ్యూల్ కోసం విభాగాన్ని అడగండి.");
            Add("No Mike timetable periods are assigned to this floor. The directory below still shows the subjects assigned to its rooms and labs.", "Indha floor-ku Mike timetable illa. Keela room/lab subjects list irukku.", "இந்தத் தளத்தில் மைக்கின் வகுப்புகள் இல்லை. கீழே உள்ள பட்டியலில் அறை மற்றும் ஆய்வகப் பாடங்கள் உள்ளன.", "इस फ़्लोर पर माइक की कक्षाएँ नहीं हैं। नीचे कमरे और लैब के विषय दिए हैं।", "ఈ ఫ్లోర్‌లో మైక్ తరగతులు లేవు. కింద గదులు, ల్యాబ్‌ల విషయాల జాబితా ఉంది.");
            Add("Help improve SCAD NAV", "SCAD NAV-a improve panna help pannunga", "SCAD NAV-ஐ மேம்படுத்த உதவுங்கள்", "SCAD NAV को बेहतर बनाने में मदद करें", "SCAD NAV మెరుగుపరచడంలో సహాయం చేయండి");
            Add("Measured corridor map · some interior positions are approximate.", "Corridor measurement map · sila interior positions approximate-a irukkum.", "அளவிடப்பட்ட நடைபாதை வரைபடம் · சில உள் இடங்கள் தோராயமானவை.", "मापा गया गलियारा नक्शा · कुछ अंदरूनी जगहों की स्थिति अनुमानित है।", "కొలిచిన కారిడార్ మ్యాప్ · కొన్ని లోపలి స్థానాలు సుమారుగా ఉన్నాయి.");
            Add("Ground Floor", "Ground Floor", "தரைத் தளம்", "भूतल", "గ్రౌండ్ ఫ్లోర్");
            Add("First Floor", "First Floor", "முதல் தளம்", "पहली मंज़िल", "మొదటి అంతస్తు");
            Add("Second Floor", "Second Floor", "இரண்டாம் தளம்", "दूसरी मंज़िल", "రెండవ అంతస్తు");
            Add("Third Floor", "Third Floor", "மூன்றாம் தளம்", "तीसरी मंज़िल", "మూడవ అంతస్తు");
            Add("Fourth Floor", "Fourth Floor", "நான்காம் தளம்", "चौथी मंज़िल", "నాలుగవ అంతస్తు");
            Add("Fifth Floor", "Fifth Floor", "ஐந்தாம் தளம்", "पाँचवीं मंज़िल", "ఐదవ అంతస్తు");
            return d;
        }

        static int LanguageIndex
        {
            get
            {
                string code = AppManager.Settings != null ? AppManager.Settings.Language : "en";
                switch (code) { case "tanglish": return 1; case "ta": return 2; case "hi": return 3; case "te": return 4; default: return 0; }
            }
        }

        public static string T(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            string[] translated;
            if (Phrases.TryGetValue(english, out translated)) return translated[LanguageIndex];
            string localized;
            return TryTranslateDynamic(english, LanguageIndex, out localized) ? localized : english;
        }

        /// <summary>Maps known localized prompt phrases back to English for offline Hopper intent matching.</summary>
        public static string QueryToEnglish(string query)
        {
            if (string.IsNullOrEmpty(query) || LanguageIndex == 0) return query;
            foreach (var pair in Phrases)
            {
                string localized = pair.Value[LanguageIndex];
                if (string.IsNullOrEmpty(localized) || string.Equals(localized, pair.Key, StringComparison.OrdinalIgnoreCase)) continue;
                int index = query.IndexOf(localized, StringComparison.OrdinalIgnoreCase);
                if (index >= 0) query = query.Substring(0, index) + pair.Key + query.Substring(index + localized.Length);
            }
            return query;
        }

        static bool TryTranslateDynamic(string text, int language, out string translated)
        {
            translated = null;
            if (text.StartsWith("Floor ", StringComparison.OrdinalIgnoreCase))
            {
                string number = text.Substring(6);
                string[] prefix = { "Floor ", "Floor ", "தளம் ", "मंज़िल ", "అంతస్తు " };
                translated = prefix[language] + number;
                return true;
            }
            if (text.StartsWith("Classes on ", StringComparison.OrdinalIgnoreCase))
            {
                string[] prefix = { "Classes on ", "Classes on ", "வகுப்புகள் · ", "कक्षाएँ · ", "తరగతులు · " };
                string floor = text.Substring("Classes on ".Length);
                translated = prefix[language] + T(floor);
                return true;
            }
            const string schedulePrefix = "Same schedule Monday to Friday for ";
            if (text.StartsWith(schedulePrefix, StringComparison.OrdinalIgnoreCase) && text.EndsWith(" months", StringComparison.OrdinalIgnoreCase))
            {
                string months = text.Substring(schedulePrefix.Length, text.Length - schedulePrefix.Length - " months".Length);
                string[] template = { "Same schedule Monday to Friday for " + months + " months", "Monday to Friday same schedule · " + months + " months", "திங்கள்–வெள்ளி ஒரே அட்டவணை · " + months + " மாதங்கள்", "सोमवार–शुक्रवार वही समय-सारणी · " + months + " महीने", "సోమ–శుక్రం ఇదే షెడ్యూల్ · " + months + " నెలలు" };
                translated = template[language];
                return true;
            }
            if (text.StartsWith("From ", StringComparison.OrdinalIgnoreCase))
            {
                string[] prefix = { "From ", "From ", "இருந்து ", "यहाँ से ", "నుండి " };
                translated = prefix[language] + text.Substring(5);
                return true;
            }
            return false;
        }

        public static string Speech(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            string[] starts = { "Turn left", "Turn right", "Bear left", "Bear right", "Take the stairs up", "Take the stairs down", "Take the lift up", "Take the lift down" };
            foreach (var phrase in starts)
                if (english.StartsWith(phrase, StringComparison.OrdinalIgnoreCase))
                    return T(phrase.StartsWith("Bear") ? (phrase.Contains("left") ? "Turn left" : "Turn right") : phrase) + english.Substring(phrase.Length);
            if (english.StartsWith("Walk ", StringComparison.OrdinalIgnoreCase)) return T("Continue straight") + english.Substring(4);
            if (english.StartsWith("Arrive at ", StringComparison.OrdinalIgnoreCase)) return T("Destination") + english.Substring(10);
            return T(english);
        }

        public static string Locale
        {
            get
            {
                string code = AppManager.Settings != null ? AppManager.Settings.Language : "en";
                switch (code) { case "ta": return "ta-IN"; case "hi": return "hi-IN"; case "te": return "te-IN"; case "tanglish": return "en-IN"; default: return "en-US"; }
            }
        }

        public static void NotifyLanguageChanged()
        {
            if (LanguageChanged != null) LanguageChanged();
        }
    }

    [DisallowMultipleComponent]
    public class LocalizedTMPText : MonoBehaviour
    {
        string _source;
        TextMeshProUGUI _text;

        public void SetSource(string source)
        {
            _source = source;
            if (_text == null) _text = GetComponent<TextMeshProUGUI>();
            Refresh();
        }

        void OnEnable()
        {
            CampusLocalization.LanguageChanged += Refresh;
            // Screens are kept alive in the navigation stack. They can miss a
            // language-change event while hidden, so always resolve their source
            // phrase again when they become active.
            Refresh();
        }
        void OnDisable() { CampusLocalization.LanguageChanged -= Refresh; }
        void Refresh()
        {
            if (_text == null) _text = GetComponent<TextMeshProUGUI>();
            if (_text != null && _source != null) _text.text = CampusLocalization.T(_source);
        }
    }
}
