using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>0.3: new birds, hummingbird buff, cases, skins, bird shop. key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> Birds03Table() { return new Dictionary<string, string[]>
        {
            { "settings.code", new[] { "Code", "Код", "Код" } },
            { "settings.code_wrong", new[] { "Wrong code", "Неверный код", "Невірний код" } },
            // birds
            { "bird.crow", new[] { "Crow", "Ворона", "Ворона" } },
            { "bird.crow.desc", new[] { "Free. A clever all-rounder: finds extra food and dashes out of trouble.", "Бесплатно. Умная универсальная птица: находит больше еды и рывком уходит от опасности.", "Безкоштовно. Розумний універсальний птах: знаходить більше їжі й ривком тікає від небезпеки." } },
            { "bird.flamingo", new[] { "Flamingo", "Фламинго", "Фламінго" } },
            { "bird.flamingo.desc", new[] { "Free. Long legs wade through shallow water; long reach and a loud call.", "Бесплатно. Длинные ноги легко бредут по мелководью; длинный удар и громкий зов.", "Безкоштовно. Довгі ноги легко бредуть мілководдям; довгий удар і гучний поклик." } },
            { "bird.bullfinch", new[] { "Bullfinch", "Снегирь", "Снігур" } },
            { "bird.bullfinch.desc", new[] { "A small, tough winter bird: barely feels the cold, turns on a dime in the air.", "Маленькая выносливая зимняя птица: почти не мёрзнет и очень вёртко летает.", "Маленький витривалий зимовий птах: майже не мерзне і дуже спритно літає." } },
            { "bird.woodpecker", new[] { "Woodpecker", "Дятел", "Дятел" } },
            { "bird.woodpecker.desc", new[] { "A chisel for a beak: fast, hard pecks and frequent critical hits.", "Клюв-долото: быстрые сильные удары и частые критические попадания.", "Дзьоб-долото: швидкі сильні удари й часті критичні влучання." } },
            { "bird.kiwi", new[] { "Kiwi", "Киви", "Ківі" } },
            { "bird.kiwi.desc", new[] { "Cannot fly, but runs fast on strong legs and takes a beating.", "Не летает, зато быстро бегает на сильных ногах и держит удар.", "Не літає, зате швидко бігає на сильних ногах і тримає удар." } },
            { "bird.phoenix", new[] { "Phoenix", "Феникс", "Фенікс" } },
            { "bird.phoenix.desc", new[] { "The legendary firebird. Extremely rare (cases only). The strongest bird: fast, tough, heals itself and explodes in a ring of fire.", "Легендарная огненная птица. Очень-очень редкая (только из кейсов). Самая сильная птица: быстрая, крепкая, сама лечится и взрывается огненным кольцом.", "Легендарний вогняний птах. Дуже-дуже рідкісний (лише з кейсів). Найсильніший птах: швидкий, міцний, сам лікується і вибухає вогняним кільцем." } },
            // passives
            { "passive.fireborn", new[] { "Born of Fire", "Рождённый огнём", "Народжений вогнем" } },
            { "passive.fireborn.desc", new[] { "Immune to cold and slowly regenerates health (1.5 HP/s).", "Не боится холода и медленно восстанавливает здоровье (1,5 ОЗ/с).", "Не боїться холоду й повільно відновлює здоров'я (1,5 ОЗ/с)." } },
            { "passive.winter_plumage", new[] { "Winter Plumage", "Зимнее оперение", "Зимове оперення" } },
            { "passive.winter_plumage.desc", new[] { "Thick feathers: cold barely slows it down.", "Густые перья: холод почти не мешает.", "Густе пір'я: холод майже не заважає." } },
            { "passive.wading_legs", new[] { "Wading Legs", "Ноги-ходули", "Ноги-ходулі" } },
            { "passive.wading_legs.desc", new[] { "Moves through water and drinks easily; long reach on the ground.", "Легко ходит по воде и пьёт; длинный удар на земле.", "Легко ходить по воді та п'є; довгий удар на землі." } },
            // abilities
            { "ability.vampire_drain", new[] { "Vampire Drain", "Вампиризм", "Вампіризм" } },
            { "ability.vampire_drain.desc", new[] { "Press E next to an enemy: latch on and drain about 15 HP per second for 5 seconds, healing yourself by the same amount.", "Нажмите E рядом с врагом: колибри присасывается и 5 секунд высасывает около 15 здоровья в секунду, леча себя на столько же.", "Натисніть E поруч із ворогом: колібрі присмоктується і 5 секунд висмоктує близько 15 здоров'я за секунду, лікуючи себе на стільки ж." } },
            { "ability.fire_nova", new[] { "Fire Nova", "Огненная вспышка", "Вогняний спалах" } },
            { "ability.fire_nova.desc", new[] { "A ring of fire bursts out, hitting and stunning every enemy within 4.5 m.", "Вокруг вырывается кольцо огня: бьёт и оглушает всех врагов в радиусе 4,5 м.", "Довкола вибухає кільце вогню: б'є та приголомшує всіх ворогів у радіусі 4,5 м." } },
            // bird select / shop
            { "select.owned", new[] { "OWNED", "ЕСТЬ", "Є" } },
            { "select.rare", new[] { "RARE", "РЕДКАЯ", "РІДКІСНА" } },
            { "select.case_only", new[] { "CASES", "КЕЙСЫ", "КЕЙСИ" } },
            { "select.buy", new[] { "BUY ◆ {0}", "КУПИТЬ ◆ {0}", "КУПИТИ ◆ {0}" } },
            { "select.open_cases", new[] { "FROM CASES", "ИЗ КЕЙСОВ", "З КЕЙСІВ" } },
            { "shop.cases_button", new[] { "CASES & BIRDS", "КЕЙСЫ И ПТИЦЫ", "КЕЙСИ ТА ПТАХИ" } },
            { "match.diamonds_won", new[] { "+{0} ◆", "+{0} ◆", "+{0} ◆" } },
            // cases screen
            { "case.title", new[] { "CASES", "КЕЙСЫ", "КЕЙСИ" } },
            { "case.tab_cases", new[] { "CASES", "КЕЙСЫ", "КЕЙСИ" } },
            { "case.tab_birds", new[] { "BIRDS", "ПТИЦЫ", "ПТАХИ" } },
            { "case.tab_skins", new[] { "SKINS", "СКИНЫ", "СКІНИ" } },
            { "case.limited", new[] { "EVENT", "ИВЕНТ", "ІВЕНТ" } },
            { "case.until", new[] { "Available until {0}", "Доступен до {0}", "Доступний до {0}" } },
            { "case.chances", new[] { "Drop chances:", "Шансы выпадения:", "Шанси випадіння:" } },
            { "case.duplicates", new[] { "Duplicates are paid back in diamonds.", "За повторки возвращаются бриллианты.", "За повтори повертаються діаманти." } },
            { "case.open", new[] { "OPEN ◆ {0}", "ОТКРЫТЬ ◆ {0}", "ВІДКРИТИ ◆ {0}" } },
            { "case.drop_cosmetic", new[] { "Random skin (colour / accessory)", "Случайный скин (цвет / аксессуар)", "Випадковий скін (колір / аксесуар)" } },
            { "case.drop_random_bird", new[] { "Random bird (not rare)", "Случайная птица (кроме редких)", "Випадковий птах (крім рідкісних)" } },
            { "case.diamonds", new[] { "{0} diamonds", "{0} бриллиантов", "{0} діамантів" } },
            { "case.not_available", new[] { "This case is not on sale now.", "Этот кейс сейчас не продаётся.", "Цей кейс зараз не продається." } },
            { "case.bought", new[] { "{0} is yours!", "{0} теперь ваш!", "{0} тепер ваш!" } },
            { "case.skin_needs_bird", new[] { "bird not owned yet", "птицы ещё нет", "птаха ще немає" } },
            { "case.no_skins", new[] { "No skins yet. Skins drop from cases.", "Скинов пока нет. Скины выпадают из кейсов.", "Скінів поки немає. Скіни випадають із кейсів." } },
            { "case.duplicate", new[] { "Already owned: +{0} ◆ instead", "Уже есть: вместо этого +{0} ◆", "Вже є: натомість +{0} ◆" } },
            { "case.added", new[] { "Added to your balance", "Добавлено на баланс", "Додано на баланс" } },
            { "case.new_item", new[] { "New! Find it in your collection.", "Новинка! Ищите в коллекции.", "Новинка! Шукайте в колекції." } },
            { "case.case_common", new[] { "Common Case", "Обычный кейс", "Звичайний кейс" } },
            { "case.case_uncommon", new[] { "Uncommon Case", "Необычный кейс", "Незвичайний кейс" } },
            { "case.case_epic", new[] { "Epic Case", "Эпический кейс", "Епічний кейс" } },
            { "case.case_mythic", new[] { "Mythic Case", "Мифический кейс", "Міфічний кейс" } },
            { "case.case_legendary", new[] { "Legendary Case", "Легендарный кейс", "Легендарний кейс" } },
            { "case.case_newyear", new[] { "New Year Case", "Новогодний кейс", "Новорічний кейс" } },
            { "case.case_halloween", new[] { "Halloween Case", "Кейс «Halloween»", "Кейс «Halloween»" } },
            // skins
            { "shop.item.skin_hummingbird_galaxy", new[] { "Galaxy Night", "Галактическая ночь", "Галактична ніч" } },
            { "shop.item.skin_hummingbird_bee", new[] { "Who Respects Bees...", "Кто пчёлок уважает...", "Хто бджілок поважає..." } },
            { "shop.item.skin_hummingbird_rainbow", new[] { "Rainbow Hummingbird", "Радужная колибри", "Райдужна колібрі" } },
            { "shop.item.skin_hummingbird_santa", new[] { "Father Frost", "Дед Мороз", "Дід Мороз" } },
            { "shop.item.skin_eagle_acid", new[] { "Acid", "Кислота", "Кислота" } },
            { "shop.item.skin_eagle_newyear", new[] { "Happy New Year 2027! (Eagle)", "С новым 2027 годом! (Орёл)", "З Новим 2027 роком! (Орел)" } },
            { "shop.item.skin_penguin_newyear", new[] { "Happy New Year 2027! (Penguin)", "С новым 2027 годом! (Пингвин)", "З Новим 2027 роком! (Пінгвін)" } },
            { "shop.item.skin_eagle_pumpkin", new[] { "Pumpkin Eagle", "Орёл из тыквы", "Орел із гарбуза" } },
            { "shop.item.skin_woodpecker_robot", new[] { "Robot", "Робот", "Робот" } },
            { "shop.item.skin_pigeon_ghost", new[] { "Ghost Pigeon", "Призрак голубь", "Привид голуб" } },
            { "shop.item.skin_crow_zombie", new[] { "Zombie Crow", "Ворона зомби", "Ворона зомбі" } },
        }; }
    }
}
