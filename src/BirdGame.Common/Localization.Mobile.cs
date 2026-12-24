using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>Phone version: touch controls and phone settings. key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> MobileTable() { return new Dictionary<string, string[]>
        {
            { "hud.touch_hint", new[] { "Left thumb: move, push further to sprint. Right thumb: drag to look. Hold the up arrow to fly. Tap the map to open it.", "Левый палец: движение, сдвинь дальше для ускорения. Правый палец: обзор. Держи стрелку вверх, чтобы лететь. Нажми на карту, чтобы открыть её.", "Лівий палець: рух, посунь далі для прискорення. Правий палець: огляд. Тримай стрілку вгору, щоб летіти. Натисни на мапу, щоб відкрити її." } },
            { "touch.send", new[] { "Send", "Отправить", "Надіслати" } },
            { "touch.map_close", new[] { "Tap to close", "Нажмите, чтобы закрыть", "Натисніть, щоб закрити" } },
            { "touch.close", new[] { "Close", "Закрыть", "Закрити" } },
            { "touch.start_match", new[] { "START MATCH", "НАЧАТЬ МАТЧ", "ПОЧАТИ МАТЧ" } },
            { "set.fps_limit", new[] { "Frame rate", "Частота кадров", "Частота кадрів" } },
            { "set.render_scale", new[] { "3D resolution", "Чёткость 3D", "Чіткість 3D" } },
            { "set.look_sensitivity", new[] { "Camera sensitivity", "Чувствительность камеры", "Чутливість камери" } },
            { "set.speed_report", new[] { "Copy speed report", "Скопировать отчёт о скорости", "Скопіювати звіт про швидкість" } },
            { "set.speed_copied", new[] { "Copied", "Скопировано", "Скопійовано" } },
            { "set.phone_note", new[] { "Resolution drops by itself while the phone is too slow or too hot. 30 frames save battery and heat.", "Чёткость сама снижается, если телефон не успевает или греется. 30 кадров экономят заряд и меньше греют.", "Чіткість сама знижується, якщо телефон не встигає або гріється. 30 кадрів економлять заряд і менше гріють." } },
            { "set.touch_help", new[] { "Left thumb: move, push past the ring to sprint.\nRight side: drag to turn the camera, also from the attack button.\nAttack: tap, or hold for a charged strike.\nUp / down arrows: fly and descend.\nTap the map: large map. Tap the prompt: eat or drink.\nBack button: pause.", "Левый палец: движение, за кольцо для ускорения.\nПравая сторона: веди пальцем, чтобы повернуть камеру, можно и с кнопки атаки.\nАтака: нажми или держи для усиленного удара.\nСтрелки вверх и вниз: полёт и снижение.\nНажми на карту: большая карта. Нажми на подсказку: есть или пить.\nКнопка «Назад»: пауза.", "Лівий палець: рух, за кільце для прискорення.\nПравий бік: веди пальцем, щоб повернути камеру, можна і з кнопки атаки.\nАтака: натисни або тримай для посиленого удару.\nСтрілки вгору і вниз: політ і зниження.\nНатисни на мапу: велика мапа. Натисни на підказку: їсти або пити.\nКнопка «Назад»: пауза." } },
        }; }
    }
}
