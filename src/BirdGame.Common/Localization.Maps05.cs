using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>0.5: seven new maps, their tags and regions. key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> Maps05Table() { return new Dictionary<string, string[]>
        {
            { "map.amber_canyon", new[] { "Amber Canyon", "Янтарный каньон", "Бурштиновий каньйон" } },
            { "map.amber_canyon.desc", new[] { "Red sandstone walls, natural arches and mesas above a dry river. Hot days, cold nights, little water.", "Стены из красного песчаника, каменные арки и столовые горы над сухим руслом. Жаркие дни, холодные ночи, мало воды.", "Стіни з червоного пісковику, кам'яні арки та столові гори над сухим руслом. Спекотні дні, холодні ночі, мало води." } },
            { "map.gull_coast", new[] { "Thousand Gull Coast", "Берег Тысячи Чаек", "Берег Тисячі Чайок" } },
            { "map.gull_coast.desc", new[] { "Sea cliffs, rock stacks and dunes around an old lighthouse. Puffins and cormorants nest above the surf.", "Морские утёсы, скалы-столбы и дюны вокруг старого маяка. Над прибоем гнездятся тупики и бакланы.", "Морські кручі, скелі-стовпи та дюни довкола старого маяка. Над прибоєм гніздяться тупики й баклани." } },
            { "map.ashen_peak", new[] { "Ashen Peak", "Пепельный пик", "Попелястий пік" } },
            { "map.ashen_peak.desc", new[] { "A smoking volcano: black basalt, glowing lava, steam and burnt trees, with green pockets of life in between.", "Дымящийся вулкан: чёрный базальт, сияющая лава, пар и обугленные деревья, а между ними зелёные островки жизни.", "Димний вулкан: чорний базальт, сяйлива лава, пара й обвуглені дерева, а між ними зелені острівці життя." } },
            { "map.lavender_hills", new[] { "Lavender Hills", "Лавандовые холмы", "Лавандові пагорби" } },
            { "map.lavender_hills.desc", new[] { "Rolling rows of lavender, stone walls, cypresses and an old mill under a mild southern sun.", "Волны лавандовых рядов, каменные ограды, кипарисы и старая мельница под мягким южным солнцем.", "Хвилі лавандових рядів, кам'яні огорожі, кипариси та старий млин під лагідним південним сонцем." } },
            { "map.coral_crown", new[] { "Coral Crown", "Коралловая корона", "Коралова корона" } },
            { "map.coral_crown.desc", new[] { "A turquoise atoll with white sand and palms, and a jungle heart full of waterfalls.", "Бирюзовый атолл с белым песком и пальмами, а в его сердце джунгли с водопадами.", "Бірюзовий атол з білим піском і пальмами, а в його серці джунглі з водоспадами." } },
            { "map.ruby_autumn", new[] { "Ruby Autumn", "Рубиновая осень", "Рубінова осінь" } },
            { "map.ruby_autumn.desc", new[] { "Maples and birches in full autumn colour around a still lake, with mist in the mornings.", "Клёны и берёзы в разгар осени вокруг тихого озера, а по утрам туман.", "Клени й берези в розпал осені довкола тихого озера, а вранці туман." } },
            { "map.sunfire_savanna", new[] { "Sunfire Savanna", "Саванна Огненного Солнца", "Савана Вогняного Сонця" } },
            { "map.sunfire_savanna.desc", new[] { "Tall golden grass, acacias, rocky kopjes and precious water holes under a low sun.", "Высокая золотая трава, акации, скалистые холмы и драгоценные водопои под низким солнцем.", "Висока золота трава, акації, скелясті пагорби й дорогоцінні водопої під низьким сонцем." } },

            { "map.tag.canyon", new[] { "Canyon", "Каньон", "Каньйон" } },
            { "map.tag.desert", new[] { "Desert", "Пустыня", "Пустеля" } },
            { "map.tag.arches", new[] { "Arches", "Арки", "Арки" } },
            { "map.tag.sea", new[] { "Sea", "Море", "Море" } },
            { "map.tag.cliffs", new[] { "Cliffs", "Утёсы", "Кручі" } },
            { "map.tag.dunes", new[] { "Dunes", "Дюны", "Дюни" } },
            { "map.tag.volcano", new[] { "Volcano", "Вулкан", "Вулкан" } },
            { "map.tag.lava", new[] { "Lava", "Лава", "Лава" } },
            { "map.tag.basalt", new[] { "Basalt", "Базальт", "Базальт" } },
            { "map.tag.lavender", new[] { "Lavender", "Лаванда", "Лаванда" } },
            { "map.tag.hills", new[] { "Hills", "Холмы", "Пагорби" } },
            { "map.tag.fields", new[] { "Fields", "Поля", "Поля" } },
            { "map.tag.tropics", new[] { "Tropics", "Тропики", "Тропіки" } },
            { "map.tag.islands", new[] { "Islands", "Острова", "Острови" } },
            { "map.tag.waterfalls", new[] { "Waterfalls", "Водопады", "Водоспади" } },
            { "map.tag.autumn", new[] { "Autumn", "Осень", "Осінь" } },
            { "map.tag.mist", new[] { "Mist", "Туман", "Туман" } },
            { "map.tag.savanna", new[] { "Savanna", "Саванна", "Савана" } },
            { "map.tag.kopjes", new[] { "Rocks", "Скалы", "Скелі" } },
            { "map.tag.water_holes", new[] { "Water holes", "Водопои", "Водопої" } },

            { "hud.region_canyon", new[] { "Canyon", "Каньон", "Каньйон" } },
            { "hud.region_coast", new[] { "Coast", "Побережье", "Узбережжя" } },
            { "hud.region_volcanic", new[] { "Volcanic Slopes", "Вулканические склоны", "Вулканічні схили" } },
            { "hud.region_lavender", new[] { "Lavender Fields", "Лавандовые поля", "Лавандові поля" } },
            { "hud.region_tropics", new[] { "Tropics", "Тропики", "Тропіки" } },
            { "hud.region_autumn", new[] { "Autumn Forest", "Осенний лес", "Осінній ліс" } },
            { "hud.region_savanna", new[] { "Savanna", "Саванна", "Савана" } },
        }; }
    }
}
