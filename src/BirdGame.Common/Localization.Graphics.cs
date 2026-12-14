using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>Strings owned by the Graphics agent (menus, shop, settings, minimap, map select). key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> GraphicsTable() { return new Dictionary<string, string[]>
        {
            // ---- settings: interface tab, Super preset, mouse bindings ----
            { "set.interface", new[] { "Interface", "Интерфейс", "Інтерфейс" } },
            { "set.minimap", new[] { "Minimap", "Миникарта", "Мінікарта" } },
            { "set.minimap_right", new[] { "Top right", "Справа вверху", "Праворуч угорі" } },
            { "set.minimap_left", new[] { "Top left", "Слева вверху", "Ліворуч угорі" } },
            { "set.minimap_zoom", new[] { "Minimap zoom", "Масштаб миникарты", "Масштаб мінікарти" } },
            { "set.minimap_rotate", new[] { "Rotate minimap with bird", "Вращать миникарту с птицей", "Обертати мінікарту з птахом" } },
            { "set.damage_numbers", new[] { "Damage numbers", "Числа урона", "Числа шкоди" } },
            { "set.camera_shake", new[] { "Camera shake", "Тряска камеры", "Тремтіння камери" } },
            { "set.preview", new[] { "Preview", "Предпросмотр", "Попередній перегляд" } },
            { "set.mouse_left", new[] { "Left mouse", "Левая кнопка мыши", "Ліва кнопка миші" } },
            { "set.mouse_right", new[] { "Right mouse", "Правая кнопка мыши", "Права кнопка миші" } },
            { "set.mouse_middle", new[] { "Middle mouse", "Средняя кнопка мыши", "Середня кнопка миші" } },
            { "set.preset_desc.low", new[] { "Low: no shadows, no post-processing. Fastest - for older laptops and integrated graphics.", "Низкие: без теней и пост-обработки. Максимальная скорость - для старых ноутбуков и встроенной графики.", "Низькі: без тіней і постобробки. Максимальна швидкість - для старих ноутбуків і вбудованої графіки." } },
            { "set.preset_desc.medium", new[] { "Medium: soft sun shadows, HDR, bloom and FXAA. Balanced for most PCs.", "Средние: мягкие тени, HDR, свечение и FXAA. Баланс для большинства ПК.", "Середні: м'які тіні, HDR, світіння і FXAA. Баланс для більшості ПК." } },
            { "set.preset_desc.high", new[] { "High: two shadow cascades, detailed terrain, denser grass and stronger bloom.", "Высокие: два каскада теней, детальный рельеф, гуще трава и сильнее свечение.", "Високі: два каскади тіней, детальний рельєф, густіша трава і сильніше світіння." } },
            { "set.preset_desc.ultra", new[] { "Ultra: three shadow cascades, MSAA 4x, long view distance and more particles.", "Ультра: три каскада теней, MSAA 4x, большая дальность и больше частиц.", "Ультра: три каскади тіней, MSAA 4x, велика дальність і більше частинок." } },
            { "set.preset_desc.super", new[] { "SUPER: 4 high-res soft shadow cascades, ambient occlusion, sun shafts, water reflections, volumetric-style clouds, denser grass. Needs a strong GPU.", "СУПЕР: 4 каскада мягких теней высокого разрешения, затенение окружения, солнечные лучи, отражения в воде, объёмные облака, густая трава. Нужна мощная видеокарта.", "СУПЕР: 4 каскади м'яких тіней високої роздільності, затінення оточення, сонячні промені, відбиття у воді, об'ємні хмари, густа трава. Потрібна потужна відеокарта." } },
            { "set.preset_desc.extreme", new[] { "EXTREME: 4 x 4096 contact-hardening (PCSS) shadows to 520 m, full-res AO, volumetric sun rays, refined water reflections and glints, aerial perspective, layered clouds, feather sheen, 2400 m view, MSAA 8x. Performance is not a goal.", "ЭКСТРИМ: тени PCSS 4 x 4096 до 520 м, полноэкранное затенение, объёмные лучи, улучшенные отражения и блики на воде, воздушная перспектива, многослойные облака, блеск перьев, дальность 2400 м, MSAA 8x. Производительность не важна.", "ЕКСТРИМ: тіні PCSS 4 x 4096 до 520 м, повноекранне затінення, об'ємні промені, покращені відбиття та відблиски на воді, повітряна перспектива, багатошарові хмари, блиск пір'я, дальність 2400 м, MSAA 8x. Продуктивність не важлива." } },
            { "set.preset_desc.custom", new[] { "Custom: your own combination of the options above.", "Свои: ваша собственная комбинация настроек.", "Власні: ваша власна комбінація налаштувань." } },
            { "action.Attack", new[] { "Attack", "Атака", "Атака" } },
            { "action.Dodge", new[] { "Dodge", "Уклонение", "Ухилення" } },
            { "action.Minimap", new[] { "Big map", "Большая карта", "Велика мапа" } },
            { "action.PlayerList", new[] { "Player list", "Список игроков", "Список гравців" } },

            // ---- minimap / big map ----
            { "minimap.title", new[] { "MAP", "КАРТА", "МАПА" } },
            { "minimap.legend", new[] { "Legend", "Обозначения", "Позначення" } },
            { "minimap.legend.you", new[] { "You", "Вы", "Ви" } },
            { "minimap.legend.players", new[] { "Players", "Игроки", "Гравці" } },
            { "minimap.legend.npc", new[] { "Birds", "Птицы", "Птахи" } },
            { "minimap.legend.hostile", new[] { "Hostile birds", "Враждебные птицы", "Ворожі птахи" } },
            { "minimap.legend.item", new[] { "Items", "Предметы", "Предмети" } },
            { "minimap.legend.nest", new[] { "Nests", "Гнёзда", "Гнізда" } },
            { "minimap.legend.water", new[] { "Water", "Вода", "Вода" } },
            { "minimap.legend.objective", new[] { "Objective", "Цель", "Ціль" } },
            { "minimap.close_hint", new[] { "Press M or Esc to close", "Нажмите M или Esc, чтобы закрыть", "Натисніть M або Esc, щоб закрити" } },

            // ---- map select ----
            { "mapselect.title", new[] { "SELECT MAP", "ВЫБОР КАРТЫ", "ВИБІР МАПИ" } },
            { "mapselect.subtitle", new[] { "Where will your bird fly today?", "Где сегодня полетает ваша птица?", "Де сьогодні полетить ваш птах?" } },
            { "mapselect.subtitle_host", new[] { "Choose the map for your server", "Выберите карту для своего сервера", "Оберіть мапу для свого сервера" } },
            { "mapselect.play", new[] { "CONTINUE", "ДАЛЕЕ", "ДАЛІ" } },
            { "mapselect.host", new[] { "CREATE SERVER", "СОЗДАТЬ СЕРВЕР", "СТВОРИТИ СЕРВЕР" } },
            { "mapselect.hint", new[] { "Left / Right to browse, Enter to confirm", "Влево / вправо - выбор, Enter - подтвердить", "Ліворуч / праворуч - вибір, Enter - підтвердити" } },

            // ---- loading screen ----
            { "loading.title", new[] { "Loading...", "Загрузка...", "Завантаження..." } },
            { "tip.label", new[] { "TIP:", "СОВЕТ:", "ПОРАДА:" } },
            { "tip.1", new[] { "Hold the attack button to charge a stronger strike.", "Удерживайте кнопку атаки, чтобы зарядить мощный удар.", "Утримуйте кнопку атаки, щоб зарядити потужний удар." } },
            { "tip.2", new[] { "Right mouse dodges - perfect against a hawk's dive.", "Правая кнопка мыши - уклонение. Идеально против пикирующего ястреба.", "Права кнопка миші - ухилення. Ідеально проти яструба, що пікірує." } },
            { "tip.3", new[] { "Press M to open the big map.", "Нажмите M, чтобы открыть большую карту.", "Натисніть M, щоб відкрити велику мапу." } },
            { "tip.4", new[] { "Crows are brave only in groups. Watch out for flocks.", "Вороны смелы только в стае. Остерегайтесь стай.", "Ворони сміливі лише зграєю. Стережіться зграй." } },
            { "tip.5", new[] { "Drink from lakes and rest on perches to recover.", "Пейте из озёр и отдыхайте на ветках, чтобы восстановиться.", "Пийте з озер і відпочивайте на гілках, щоб відновитися." } },
            { "tip.6", new[] { "Penguins cannot fly, but they slide fast on snow and swim well.", "Пингвины не летают, но быстро скользят по снегу и отлично плавают.", "Пінгвіни не літають, але швидко ковзають снігом і чудово плавають." } },
            { "tip.7", new[] { "Diamonds are earned from challenges - spend them in the shop.", "Алмазы даются за испытания - тратьте их в магазине.", "Алмази даються за випробування - витрачайте їх у магазині." } },
            { "tip.8", new[] { "Try the SUPER graphics preset if your PC is powerful.", "Попробуйте графику СУПЕР, если у вас мощный ПК.", "Спробуйте графіку СУПЕР, якщо у вас потужний ПК." } },

            // ---- shop redesign ----
            { "shop.featured", new[] { "FEATURED", "ХИТ", "ХІТ" } },
            { "shop.view", new[] { "VIEW", "СМОТРЕТЬ", "ДИВИТИСЯ" } },
            { "shop.drag_rotate", new[] { "Drag to rotate", "Потяните, чтобы повернуть", "Потягніть, щоб повернути" } },
            { "shop.rarity.common", new[] { "Common", "Обычный", "Звичайний" } },
            { "shop.rarity.rare", new[] { "Rare", "Редкий", "Рідкісний" } },
            { "shop.rarity.epic", new[] { "Epic", "Эпический", "Епічний" } },
            { "shop.rarity.legendary", new[] { "Legendary", "Легендарный", "Легендарний" } },
        }; }
    }
}
