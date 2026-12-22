using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>Strings owned by the 3D Model agent (map names and descriptions, species names). key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> WorldTable() { return new Dictionary<string, string[]>
        {
            // maps
            { "map.forest_valley", new[] { "Forest Valley", "Лесная долина", "Лісова долина" } },
            { "map.forest_valley.desc", new[] { "The classic valley: forest on the left, a frozen winter heart in the middle, open plains on the right.", "Классическая долина: лес слева, замёрзшее зимнее сердце в центре, открытые равнины справа.", "Класична долина: ліс ліворуч, замерзле зимове серце посередині, відкриті рівнини праворуч." } },
            { "map.snowy_fall", new[] { "Snowy Fall", "Снежная осень", "Сніжна осінь" } },
            { "map.snowy_fall.desc", new[] { "A deep, snow-laden forest with frozen lakes and streams and a small windswept snowy plain.", "Глубокий заснеженный лес с замёрзшими озёрами и ручьями и небольшой продуваемой снежной равниной.", "Глибокий засніжений ліс із замерзлими озерами та струмками й невеликою продуваною сніжною рівниною." } },
            { "map.endless_forest", new[] { "Endless Forest", "Бесконечный лес", "Безкраїй ліс" } },
            { "map.endless_forest.desc", new[] { "Forest as far as the eye can see: ancient giant trees, mossy groves, ferns, streams and hidden meadows.", "Лес до самого горизонта: древние деревья-великаны, замшелые рощи, папоротники, ручьи и скрытые поляны.", "Ліс аж до обрію: прадавні дерева-велетні, замшілі гаї, папороті, струмки та приховані галявини." } },
            { "map.tag.forest", new[] { "Forest", "Лес", "Ліс" } },
            { "map.tag.winter", new[] { "Winter", "Зима", "Зима" } },
            { "map.tag.plains", new[] { "Plains", "Равнины", "Рівнини" } },
            { "map.tag.lakes", new[] { "Lakes", "Озёра", "Озера" } },
            { "map.tag.snowy_forest", new[] { "Snowy forest", "Снежный лес", "Сніжний ліс" } },
            { "map.tag.snowy_plains", new[] { "Snowy plains", "Снежные равнины", "Сніжні рівнини" } },
            { "map.tag.frozen_lakes", new[] { "Frozen lakes", "Замёрзшие озёра", "Замерзлі озера" } },
            { "map.tag.deep_forest", new[] { "Deep forest", "Глухой лес", "Глибокий ліс" } },
            { "map.tag.ancient_trees", new[] { "Ancient trees", "Древние деревья", "Прадавні дерева" } },
            { "map.tag.streams", new[] { "Streams", "Ручьи", "Струмки" } },
            // regions added in 0.2 (the 0.1 ones are hud.region_forest / _winter / _plains)
            { "hud.region_snowy_forest", new[] { "Snowy Forest", "Снежный лес", "Сніжний ліс" } },
            { "hud.region_snowy_plains", new[] { "Snowy Plains", "Снежные равнины", "Сніжні рівнини" } },
            { "hud.region_deep_forest", new[] { "Deep Forest", "Глухой лес", "Глибокий ліс" } },
            // new species (names only; descriptions/stats belong to the Code agent)
            { "bird.falcon", new[] { "Peregrine Falcon", "Сапсан", "Сапсан" } },
            { "bird.snowy_owl", new[] { "Snowy Owl", "Полярная сова", "Біла сова" } },
            { "bird.penguin", new[] { "Penguin", "Пингвин", "Пінгвін" } },
            { "bird.toucan", new[] { "Toucan", "Тукан", "Тукан" } },
            { "npc.hawk", new[] { "Hawk", "Ястреб", "Яструб" } },
            { "npc.crow", new[] { "Crow", "Ворона", "Ворона" } },
            { "npc.golden_eagle", new[] { "Golden Eagle", "Беркут", "Беркут" } },
            { "npc.great_horned_owl", new[] { "Great Horned Owl", "Виргинский филин", "Віргінський пугач" } },
            { "npc.barn_owl", new[] { "Barn Owl", "Сипуха", "Сипуха" } },
            { "npc.jay", new[] { "Eurasian Jay", "Сойка", "Сойка" } },
            { "npc.blackbird", new[] { "Blackbird", "Чёрный дрозд", "Чорний дрізд" } },
            { "npc.cardinal", new[] { "Northern Cardinal", "Красный кардинал", "Червоний кардинал" } },
            { "npc.goldfinch", new[] { "Goldfinch", "Щегол", "Щиголь" } },
            { "npc.blue_tit", new[] { "Blue Tit", "Лазоревка", "Блакитна синиця" } },
            { "npc.kingfisher", new[] { "Kingfisher", "Зимородок", "Рибалочка" } },
            { "npc.grey_heron", new[] { "Grey Heron", "Серая цапля", "Сіра чапля" } },
            { "npc.mute_swan", new[] { "Mute Swan", "Лебедь-шипун", "Лебідь-шипун" } },
            { "npc.puffin", new[] { "Atlantic Puffin", "Тупик", "Тупик" } },
            { "npc.peafowl", new[] { "Peacock", "Павлин", "Павич" } },
            { "npc.mallard", new[] { "Mallard", "Кряква", "Крижень" } },
            { "npc.cormorant", new[] { "Great Cormorant", "Большой баклан", "Великий баклан" } },
            { "npc.pheasant", new[] { "Pheasant", "Фазан", "Фазан" } },
            { "npc.snow_bunting", new[] { "Snow Bunting", "Пуночка", "Пуночка" } },
        }; }
    }
}
