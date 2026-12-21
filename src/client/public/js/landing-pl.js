// The landing page in Polish (FR-60). js/boot.js loads this file only for guests whose language is
// Polish; it replaces the texts marked with data-i18n* in index.html and shows the page. The app's
// own texts are in src/app/i18n/pl.json. Keep the keys in step with index.html
// (e2e/languages.spec.ts checks them).
(function () {
    var texts = {
        title: 'Sucrology – organizer kolekcji saszetek cukru ze sprawdzaniem po zdjęciu',
        metaDescription: 'Skataloguj swoją kolekcję saszetek cukru i w kilka sekund sprawdź, czy już masz daną saszetkę: zrób zdjęcie, a Sucrology porówna je z każdą saszetką w kolekcji.',
        brandHome: 'Sucrology – strona główna',
        navMain: 'Główne',
        navFooter: 'Stopka',
        navHow: 'Jak to działa',
        navFeatures: 'Funkcje',
        navAbout: 'Czym jest sukrologia?',
        navFaq: 'FAQ',
        language: 'Język',
        signIn: 'Zaloguj się',
        eyebrow: 'Dla kolekcjonerów saszetek cukru',
        heroTitle: 'W kilka sekund sprawdź, czy saszetka cukru jest już w Twojej kolekcji',
        heroLead: 'Sucrology przechowuje całą Twoją kolekcję saszetek, patyczków i torebek z cukrem w jednym miejscu. Zrób zdjęcie nowej saszetki, a aplikacja przeszuka za Ciebie kolekcję, nawet jeśli masz ich tysiące.',
        heroSignIn: 'Zaloguj się do kolekcji',
        heroHow: 'Zobacz, jak to działa',
        checkBrowser: 'Działa w przeglądarce na telefonie i komputerze',
        checkPrivate: 'Twoja kolekcja pozostaje prywatna',
        phoneLabel: 'Aplikacja na telefonie informuje, że sfotografowana saszetka cukru jest już w kolekcji',
        phoneBar: 'Sprawdź saszetkę',
        phoneBadge: 'Już jest w Twojej kolekcji',
        phoneMeta: 'Portugalia · dodano 12.03.2025',
        phoneOpen: 'Otwórz',
        phoneAnother: 'Sprawdź kolejną',
        howIntro: 'Trzy kroki: od saszetki na kawiarnianym stoliku do porządnego wpisu w kolekcji.',
        step1Title: 'Zrób zdjęcie',
        step1Text: 'Sfotografuj saszetkę aparatem w telefonie albo wybierz zdjęcie, które już masz.',
        step2Title: 'Sprawdź kolekcję',
        step2Text: 'Sucrology porównuje zdjęcie z każdą Twoją saszetką i pokazuje najbardziej podobne obok siebie.',
        step3Title: 'Zapisz albo pomiń',
        step3Text: 'Nowa? Zapisz ją z krajem, tagami i informacją, od kogo ją masz. Już ją masz? Wiesz o tym, zanim zabierzesz ją do domu.',
        featuresTitle: 'Wszystko o Twojej kolekcji w jednym miejscu',
        f1Title: 'Wykrywanie duplikatów po zdjęciu',
        f1Text: 'Aplikacja patrzy na zdjęcie, nie tylko na nazwę, więc znajduje tę samą saszetkę, nawet gdy jest obrócona lub sfotografowana w innym świetle.',
        f2Title: 'Pełny katalog',
        f2Text: 'Nazwa, kraj, tagi, notatki i zdjęcia każdej saszetki – wszystko w jednym miejscu, które możesz przeglądać.',
        f3Title: 'Od kogo ją masz',
        f3Text: 'Pamiętaj, który znajomy lub kolekcjoner dał Ci każdą saszetkę.',
        f4Title: 'Wyszukiwanie po nazwie',
        f4Text: 'Znajdź saszetkę po tym, co jest na niej nadrukowane, nawet jeśli wpiszesz to trochę inaczej.',
        f5Title: 'Na Twoim telefonie',
        f5Text: 'Otwórz ją w przeglądarce lub dodaj do ekranu głównego jak aplikację. Działa na Androidzie, iPhonie i komputerach.',
        f6Title: 'Domyślnie prywatna',
        f6Text: 'Tylko Ty widzisz swoją kolekcję. Zaloguj się kontem Google.',
        about1: 'Sukrologia to hobby polegające na kolekcjonowaniu saszetek cukru: małych papierowych patyczków, saszetek i torebek podawanych do kawy i herbaty w kawiarniach, hotelach, pociągach i samolotach na całym świecie. Kolekcjonerzy, czyli sukrolodzy, przywożą je z podróży, wymieniają się nimi i często mają ich tysiące.',
        about2: 'Gdy kolekcja przekroczy kilkaset saszetek, trudno pamiętać, co już się ma. Sucrology.app powstała, by szybko odpowiadać na jedno pytanie: <strong>czy już mam tę saszetkę?</strong>',
        faqTitle: 'Najczęściej zadawane pytania',
        q1: 'Jak działa sprawdzanie po zdjęciu?',
        a1: 'Porównuje kształt, kolory i nadrukowane szczegóły saszetki ze zdjęciami w Twojej kolekcji, a także sprawdza wpisaną nazwę. Widzisz najbardziej podobne saszetki i sam decydujesz.',
        q2: 'Czy muszę coś instalować?',
        a2: 'Nie. Działa w przeglądarce. Na telefonie możesz dodać ją do ekranu głównego, by otwierała się jak aplikacja.',
        q3: 'Kto widzi moją kolekcję?',
        a3: 'Tylko Ty. Twoje saszetki i zdjęcia są widoczne po zalogowaniu.',
        q4: 'Z jakimi saszetkami cukru działa?',
        a4: 'Z patyczkami, kwadratowymi i prostokątnymi saszetkami oraz papierowymi torebkami. Ze wszystkim, co płaskie i da się sfotografować.',
        ctaTitle: 'Miej kolekcję zawsze przy sobie',
        ctaText: 'Zaloguj się, by zobaczyć swoje saszetki i sprawdzać nowe, gdziekolwiek jesteś.',
        footerAbout: 'Organizer kolekcji saszetek cukru ze sprawdzaniem po zdjęciu, które powie Ci, czy już masz daną saszetkę.'
    };

    function apply() {
        var each = function (attribute, set) {
            var elements = document.querySelectorAll('[' + attribute + ']');
            for (var i = 0; i < elements.length; i++) {
                var text = texts[elements[i].getAttribute(attribute)];
                if (text !== undefined) {
                    set(elements[i], text);
                }
            }
        };
        each('data-i18n', function (e, t) { e.textContent = t; });
        // Only for this file's own texts, which may contain simple markup.
        each('data-i18n-html', function (e, t) { e.innerHTML = t; });
        each('data-i18n-aria', function (e, t) { e.setAttribute('aria-label', t); });
        each('data-i18n-content', function (e, t) { e.setAttribute('content', t); });
        document.documentElement.classList.remove('i18n-pending');
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', apply);
    } else {
        apply();
    }
})();
