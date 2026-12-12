using System.Collections.Generic;

namespace BirdGame.Common
{
    /// <summary>
    /// String tables for English, Russian and Ukrainian. Usage: Localization.T("menu.play").
    /// Missing keys fall back to English, then to the key itself (so gaps are visible, never crash).
    /// To add a string: add one line to Table with all three translations.
    /// </summary>
    public static class Localization
    {
        public static readonly string[] Languages = { "en", "ru", "uk" };
        public static readonly string[] LanguageNames = { "English", "Русский", "Українська" };

        static string _current = "en";
        public static string Current { get { return _current; } set { _current = IsSupported(value) ? value : "en"; } }

        public static bool IsSupported(string lang) { return lang == "en" || lang == "ru" || lang == "uk"; }

        static int Index(string lang) { return lang == "ru" ? 1 : lang == "uk" ? 2 : 0; }

        public static string T(string key) { return Get(key, _current); }

        public static string Get(string key, string lang)
        {
            string[] row;
            if (!Table.TryGetValue(key, out row)) return key;
            string s = row[Index(lang)];
            return string.IsNullOrEmpty(s) ? row[0] : s;
        }

        public static string Format(string key, params object[] args) { return string.Format(T(key), args); }

        public static bool HasKey(string key) { return Table.ContainsKey(key); }
        public static IEnumerable<string> Keys { get { return Table.Keys; } }

        /// <summary>key -> { en, ru, uk }</summary>
        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // ---------------- Main menu ----------------
            { "menu.play", new[] { "PLAY", "ИГРАТЬ", "ГРАТИ" } },
            { "menu.shop", new[] { "SHOP", "МАГАЗИН", "МАГАЗИН" } },
            { "menu.multiplayer", new[] { "MULTIPLAYER", "МУЛЬТИПЛЕЕР", "МУЛЬТИПЛЕЄР" } },
            { "menu.settings", new[] { "SETTINGS", "НАСТРОЙКИ", "НАЛАШТУВАННЯ" } },
            { "menu.exit", new[] { "EXIT", "ВЫХОД", "ВИХІД" } },
            { "menu.back", new[] { "BACK", "НАЗАД", "НАЗАД" } },
            { "menu.local_mode", new[] { "LOCAL MODE", "ЛОКАЛЬНЫЙ РЕЖИМ", "ЛОКАЛЬНИЙ РЕЖИМ" } },
            { "menu.continue", new[] { "CONTINUE", "ПРОДОЛЖИТЬ", "ПРОДОВЖИТИ" } },
            { "menu.new_game", new[] { "NEW GAME", "НОВАЯ ИГРА", "НОВА ГРА" } },
            { "menu.multiplayer_closed", new[] { "MULTIPLAYER SERVERS ARE NOT OPEN YET.", "СЕРВЕРЫ МУЛЬТИПЛЕЕРА ЕЩЁ НЕ ОТКРЫТЫ.", "СЕРВЕРИ МУЛЬТИПЛЕЄРА ЩЕ НЕ ВІДКРИТІ." } },
            { "menu.ok", new[] { "OK", "ОК", "ОК" } },
            { "menu.cancel", new[] { "CANCEL", "ОТМЕНА", "СКАСУВАТИ" } },
            { "menu.resume", new[] { "RESUME", "ПРОДОЛЖИТЬ", "ПРОДОВЖИТИ" } },
            { "menu.save_and_quit", new[] { "SAVE AND QUIT TO MENU", "СОХРАНИТЬ И ВЫЙТИ В МЕНЮ", "ЗБЕРЕГТИ І ВИЙТИ В МЕНЮ" } },
            { "menu.paused", new[] { "PAUSED", "ПАУЗА", "ПАУЗА" } },
            { "menu.select_bird", new[] { "CHOOSE YOUR BIRD", "ВЫБЕРИТЕ ПТИЦУ", "ОБЕРІТЬ ПТАХА" } },
            { "menu.start", new[] { "START", "НАЧАТЬ", "ПОЧАТИ" } },
            { "menu.free", new[] { "FREE", "БЕСПЛАТНО", "БЕЗКОШТОВНО" } },
            { "menu.passive", new[] { "Passive", "Пассивный навык", "Пасивна навичка" } },
            { "menu.active", new[] { "Ability [Q]", "Способность [Q]", "Здібність [Q]" } },
            { "menu.cannot_fly", new[] { "Cannot fly", "Не умеет летать", "Не вміє літати" } },
            { "menu.loading", new[] { "LOADING FOREST VALLEY...", "ЗАГРУЗКА ЛЕСНОЙ ДОЛИНЫ...", "ЗАВАНТАЖЕННЯ ЛІСОВОЇ ДОЛИНИ..." } },
            { "menu.saved", new[] { "Game saved", "Игра сохранена", "Гру збережено" } },
            { "menu.died", new[] { "YOUR BIRD HAS FALLEN", "ВАША ПТИЦА ПОГИБЛА", "ВАШ ПТАХ ЗАГИНУВ" } },
            { "menu.respawn", new[] { "RESPAWN AT NEST", "ВОЗРОДИТЬСЯ У ГНЕЗДА", "ВІДРОДИТИСЯ БІЛЯ ГНІЗДА" } },

            // ---------------- Birds ----------------
            { "bird.parrot", new[] { "Parrot", "Попугай", "Папуга" } },
            { "bird.hummingbird", new[] { "Hummingbird", "Колибри", "Колібрі" } },
            { "bird.eagle", new[] { "Eagle", "Орёл", "Орел" } },
            { "bird.raven", new[] { "Raven", "Ворон", "Ворон" } },
            { "bird.ostrich", new[] { "Ostrich", "Страус", "Страус" } },
            { "bird.pigeon", new[] { "Pigeon", "Голубь", "Голуб" } },
            { "passive.mimicry", new[] { "Mimicry", "Мимикрия", "Мімікрія" } },
            { "passive.lightweight_wings", new[] { "Lightweight Wings", "Лёгкие крылья", "Легкі крила" } },
            { "passive.sharp_sight", new[] { "Sharp Sight", "Острое зрение", "Гострий зір" } },
            { "passive.cunning", new[] { "Cunning", "Хитрость", "Хитрість" } },
            { "passive.powerful_legs", new[] { "Powerful Legs", "Сильные ноги", "Сильні ноги" } },
            { "passive.urban_habit", new[] { "Urban Habit", "Городская привычка", "Міська звичка" } },
            { "ability.echo_call", new[] { "Echo Call", "Эхо-зов", "Ехо-поклик" } },
            { "ability.quick_dash", new[] { "Quick Dash", "Быстрый рывок", "Швидкий ривок" } },
            { "ability.sky_dive", new[] { "Sky Dive", "Пике", "Піке" } },
            { "ability.shadow_flight", new[] { "Shadow Flight", "Теневой полёт", "Тіньовий політ" } },
            { "ability.power_sprint", new[] { "Power Sprint", "Мощный спринт", "Потужний спринт" } },
            { "ability.air_brake", new[] { "Air Brake", "Воздушный тормоз", "Повітряне гальмо" } },
            { "ability.ready", new[] { "READY", "ГОТОВО", "ГОТОВО" } },

            // ---------------- NPC species ----------------
            { "npc.blue_jay", new[] { "Blue Jay", "Голубая сойка", "Блакитна сойка" } },
            { "npc.woodpecker", new[] { "Woodpecker", "Дятел", "Дятел" } },
            { "npc.owl", new[] { "Owl", "Сова", "Сова" } },
            { "npc.robin", new[] { "Robin", "Малиновка", "Вільшанка" } },
            { "npc.wild_goose", new[] { "Wild Goose", "Дикий гусь", "Дика гуска" } },
            { "npc.magpie", new[] { "Magpie", "Сорока", "Сорока" } },

            // ---------------- Survival / HUD ----------------
            { "stat.hp", new[] { "HP", "ЗДОРОВЬЕ", "ЗДОРОВ'Я" } },
            { "stat.hunger", new[] { "Hunger", "Голод", "Голод" } },
            { "stat.thirst", new[] { "Thirst", "Жажда", "Спрага" } },
            { "stat.stamina", new[] { "Stamina", "Выносливость", "Витривалість" } },
            { "stat.temperature", new[] { "Temperature", "Температура", "Температура" } },
            { "hud.cold", new[] { "You are freezing! Leave the snow or eat.", "Вы замерзаете! Покиньте снег или поешьте.", "Ви замерзаєте! Залиште сніг або поїжте." } },
            { "hud.starving", new[] { "Starving! Find berries, seeds or acorns.", "Голод! Найдите ягоды, семена или жёлуди.", "Голод! Знайдіть ягоди, насіння або жолуді." } },
            { "hud.dehydrated", new[] { "Dehydrated! Drink from a lake [E].", "Обезвоживание! Попейте из озера [E].", "Зневоднення! Попийте з озера [E]." } },
            { "hud.press_e_pick", new[] { "[E] Pick up {0}", "[E] Подобрать: {0}", "[E] Підібрати: {0}" } },
            { "hud.press_e_drink", new[] { "[E] Drink", "[E] Пить", "[E] Пити" } },
            { "hud.voice_on", new[] { "MIC", "МИК", "МІК" } },
            { "hud.region_forest", new[] { "Forest", "Лес", "Ліс" } },
            { "hud.region_winter", new[] { "Winter", "Зима", "Зима" } },
            { "hud.region_plains", new[] { "Plains", "Равнины", "Рівнини" } },
            { "hud.forest_valley", new[] { "FOREST VALLEY", "ЛЕСНАЯ ДОЛИНА", "ЛІСОВА ДОЛИНА" } },

            // ---------------- Items ----------------
            { "item.berries", new[] { "Berries", "Ягоды", "Ягоди" } },
            { "item.water", new[] { "Water", "Вода", "Вода" } },
            { "item.seeds", new[] { "Seeds", "Семена", "Насіння" } },
            { "item.acorns", new[] { "Acorns", "Жёлуди", "Жолуді" } },
            { "item.ice_crystals", new[] { "Ice crystals", "Ледяные кристаллы", "Крижані кристали" } },
            { "item.feathers", new[] { "Feathers", "Перья", "Пір'я" } },
            { "inv.title", new[] { "INVENTORY", "ИНВЕНТАРЬ", "ІНВЕНТАР" } },
            { "inv.use", new[] { "Click an item to use it", "Нажмите на предмет, чтобы использовать", "Натисніть на предмет, щоб використати" } },
            { "inv.empty", new[] { "Empty", "Пусто", "Порожньо" } },

            // ---------------- Chat ----------------
            { "chat.title", new[] { "LOCAL CHAT", "ЛОКАЛЬНЫЙ ЧАТ", "ЛОКАЛЬНИЙ ЧАТ" } },
            { "chat.hint", new[] { "Enter to send, Esc to close. Messages stay on this PC.", "Enter — отправить, Esc — закрыть. Сообщения остаются на этом ПК.", "Enter — надіслати, Esc — закрити. Повідомлення залишаються на цьому ПК." } },
            { "chat.local_only", new[] { "Local Mode: chat is not sent anywhere (no multiplayer servers yet).", "Локальный режим: чат никуда не отправляется (серверов пока нет).", "Локальний режим: чат нікуди не надсилається (серверів поки немає)." } },

            // ---------------- Shop ----------------
            { "shop.title", new[] { "SHOP", "МАГАЗИН", "МАГАЗИН" } },
            { "shop.balance", new[] { "Balance", "Баланс", "Баланс" } },
            { "shop.buy", new[] { "BUY", "КУПИТЬ", "КУПИТИ" } },
            { "shop.owned", new[] { "OWNED", "КУПЛЕНО", "ПРИДБАНО" } },
            { "shop.equip", new[] { "EQUIP", "НАДЕТЬ", "ОДЯГНУТИ" } },
            { "shop.equipped", new[] { "EQUIPPED", "НАДЕТО", "ОДЯГНЕНО" } },
            { "shop.unequip", new[] { "UNEQUIP", "СНЯТЬ", "ЗНЯТИ" } },
            { "shop.confirm", new[] { "Buy {0} for {1} diamonds?", "Купить {0} за {1} алмазов?", "Купити {0} за {1} діамантів?" } },
            { "shop.not_enough", new[] { "Not enough diamonds.", "Недостаточно алмазов.", "Недостатньо діамантів." } },
            { "shop.cosmetic_only", new[] { "Cosmetic items only. No real-money purchases in the beta.", "Только косметика. В бете нет покупок за реальные деньги.", "Лише косметика. У беті немає покупок за реальні гроші." } },
            { "shop.cat_colors", new[] { "Feather colors", "Цвета перьев", "Кольори пір'я" } },
            { "shop.cat_accessories", new[] { "Accessories", "Аксессуары", "Аксесуари" } },
            { "shop.for_bird", new[] { "Preview bird", "Птица для просмотра", "Птах для перегляду" } },
            { "shop.earn_hint", new[] { "Earn diamonds through achievements and challenges.", "Зарабатывайте алмазы за достижения и испытания.", "Заробляйте діаманти за досягнення та випробування." } },

            // ---------------- Settings ----------------
            { "set.graphics", new[] { "Graphics", "Графика", "Графіка" } },
            { "set.audio", new[] { "Audio", "Звук", "Звук" } },
            { "set.controls", new[] { "Controls", "Управление", "Керування" } },
            { "set.language", new[] { "Language", "Язык", "Мова" } },
            { "set.preset", new[] { "Quality preset", "Пресет качества", "Пресет якості" } },
            { "set.low", new[] { "Low", "Низкое", "Низька" } },
            { "set.medium", new[] { "Medium", "Среднее", "Середня" } },
            { "set.high", new[] { "High", "Высокое", "Висока" } },
            { "set.ultra", new[] { "Ultra", "Ультра", "Ультра" } },
            { "set.custom", new[] { "Custom", "Своё", "Власна" } },
            { "set.off", new[] { "Off", "Выкл", "Вимк" } },
            { "set.on", new[] { "On", "Вкл", "Увімк" } },
            { "set.resolution", new[] { "Resolution", "Разрешение", "Роздільна здатність" } },
            { "set.fullscreen", new[] { "Fullscreen", "Полноэкранный режим", "Повноекранний режим" } },
            { "set.windowed", new[] { "Windowed", "Оконный режим", "Віконний режим" } },
            { "set.vsync", new[] { "VSync", "Вертикальная синхронизация", "Вертикальна синхронізація" } },
            { "set.shadows", new[] { "Shadows", "Тени", "Тіні" } },
            { "set.textures", new[] { "Textures", "Текстуры", "Текстури" } },
            { "set.view_distance", new[] { "View distance", "Дальность обзора", "Дальність огляду" } },
            { "set.antialiasing", new[] { "Anti-aliasing", "Сглаживание", "Згладжування" } },
            { "set.effects", new[] { "Effects", "Эффекты", "Ефекти" } },
            { "set.fov", new[] { "Field of view", "Поле зрения", "Поле зору" } },
            { "set.master", new[] { "Master volume", "Общая громкость", "Загальна гучність" } },
            { "set.music", new[] { "Music", "Музыка", "Музика" } },
            { "set.sfx", new[] { "Sound effects", "Звуковые эффекты", "Звукові ефекти" } },
            { "set.environment", new[] { "Environment", "Окружение", "Оточення" } },
            { "set.microphone", new[] { "Microphone (voice reactions)", "Микрофон (реакции на голос)", "Мікрофон (реакції на голос)" } },
            { "set.mic_device", new[] { "Input device", "Устройство ввода", "Пристрій введення" } },
            { "set.mic_sensitivity", new[] { "Mic sensitivity", "Чувствительность микрофона", "Чутливість мікрофона" } },
            { "set.mic_privacy", new[] { "Microphone audio is analysed only for loudness on this PC. It is never recorded or sent anywhere.", "Звук микрофона анализируется только по громкости на этом ПК. Он не записывается и никуда не отправляется.", "Звук мікрофона аналізується лише за гучністю на цьому ПК. Він не записується і нікуди не надсилається." } },
            { "set.mouse_sensitivity", new[] { "Mouse sensitivity", "Чувствительность мыши", "Чутливість миші" } },
            { "set.invert_y", new[] { "Invert mouse Y", "Инвертировать мышь по Y", "Інвертувати мишу по Y" } },
            { "set.key_bindings", new[] { "Key bindings", "Назначение клавиш", "Призначення клавіш" } },
            { "set.press_key", new[] { "Press a key...", "Нажмите клавишу...", "Натисніть клавішу..." } },
            { "set.reset_defaults", new[] { "Reset to defaults", "Сбросить", "Скинути" } },
            { "set.apply", new[] { "APPLY", "ПРИМЕНИТЬ", "ЗАСТОСУВАТИ" } },
            { "set.restart_needed", new[] { "Some changes apply after restarting the game.", "Некоторые изменения вступят в силу после перезапуска.", "Деякі зміни набудуть чинності після перезапуску." } },

            { "action.MoveForward", new[] { "Move forward", "Вперёд", "Вперед" } },
            { "action.MoveBack", new[] { "Move back", "Назад", "Назад" } },
            { "action.MoveLeft", new[] { "Move left", "Влево", "Ліворуч" } },
            { "action.MoveRight", new[] { "Move right", "Вправо", "Праворуч" } },
            { "action.Fly", new[] { "Fly / flap / jump", "Полёт / взмах / прыжок", "Політ / змах / стрибок" } },
            { "action.Descend", new[] { "Descend", "Снижение", "Зниження" } },
            { "action.Sprint", new[] { "Sprint", "Бег / ускорение", "Біг / прискорення" } },
            { "action.Chat", new[] { "Text chat", "Текстовый чат", "Текстовий чат" } },
            { "action.Voice", new[] { "Voice input", "Голосовой ввод", "Голосове введення" } },
            { "action.Ability", new[] { "Active ability", "Способность", "Здібність" } },
            { "action.Inventory", new[] { "Inventory", "Инвентарь", "Інвентар" } },
            { "action.Interact", new[] { "Interact / eat / drink", "Действие / есть / пить", "Дія / їсти / пити" } },
            { "action.Call", new[] { "Bird call", "Птичий зов", "Пташиний поклик" } },
            { "action.Pause", new[] { "Pause menu", "Меню паузы", "Меню паузи" } },

            // ---------------- Launcher ----------------
            { "launcher.title", new[] { "BIRD GAME LAUNCHER", "BIRD GAME LAUNCHER", "BIRD GAME LAUNCHER" } },
            { "launcher.welcome", new[] { "Welcome to BIRD GAME BETA GRAPHICS", "Добро пожаловать в BIRD GAME BETA GRAPHICS", "Ласкаво просимо до BIRD GAME BETA GRAPHICS" } },
            { "launcher.setup", new[] { "First-time setup", "Первоначальная настройка", "Початкове налаштування" } },
            { "launcher.step", new[] { "Step {0} of {1}", "Шаг {0} из {1}", "Крок {0} з {1}" } },
            { "launcher.choose_language", new[] { "Choose your language", "Выберите язык", "Оберіть мову" } },
            { "launcher.next", new[] { "NEXT", "ДАЛЕЕ", "ДАЛІ" } },
            { "launcher.prev", new[] { "BACK", "НАЗАД", "НАЗАД" } },
            { "launcher.finish", new[] { "FINISH", "ГОТОВО", "ГОТОВО" } },
            { "launcher.play", new[] { "PLAY", "ИГРАТЬ", "ГРАТИ" } },
            { "launcher.settings", new[] { "Settings", "Настройки", "Налаштування" } },
            { "launcher.verify", new[] { "Verify / repair files", "Проверить / восстановить файлы", "Перевірити / відновити файли" } },
            { "launcher.syscheck", new[] { "System check", "Проверка системы", "Перевірка системи" } },
            { "launcher.save", new[] { "Save", "Сохранить", "Зберегти" } },
            { "launcher.version", new[] { "Version", "Версия", "Версія" } },
            { "launcher.offline", new[] { "Offline mode: automatic updates are not available yet. Download new versions from the GitHub releases page.", "Офлайн-режим: автообновления пока недоступны. Скачивайте новые версии со страницы GitHub.", "Офлайн-режим: автооновлення поки недоступні. Завантажуйте нові версії зі сторінки GitHub." } },
            { "launcher.no_account", new[] { "No account needed. Everything runs locally.", "Аккаунт не нужен. Всё работает локально.", "Обліковий запис не потрібен. Усе працює локально." } },
            { "launcher.game_missing", new[] { "The game executable was not found: {0}. Use 'Verify / repair files' or re-extract the ZIP.", "Не найден исполняемый файл игры: {0}. Используйте «Проверить / восстановить файлы» или распакуйте ZIP заново.", "Не знайдено виконуваний файл гри: {0}. Скористайтеся «Перевірити / відновити файли» або розпакуйте ZIP знову." } },
            { "launcher.verify_ok", new[] { "All {0} game files are present and intact.", "Все {0} файлов игры на месте и не повреждены.", "Усі {0} файлів гри на місці й не пошкоджені." } },
            { "launcher.verify_bad", new[] { "{0} file(s) are missing or damaged:", "{0} файл(ов) отсутствуют или повреждены:", "{0} файл(ів) відсутні або пошкоджені:" } },
            { "launcher.verify_repair_hint", new[] { "Re-extract the original ZIP into this folder to repair them. Your settings and saves are kept.", "Распакуйте исходный ZIP в эту папку, чтобы восстановить их. Настройки и сохранения сохранятся.", "Розпакуйте вихідний ZIP у цю теку, щоб відновити їх. Налаштування та збереження залишаться." } },
            { "launcher.no_manifest", new[] { "File manifest not found; cannot verify (developer build?).", "Манифест файлов не найден; проверка невозможна (сборка разработчика?).", "Маніфест файлів не знайдено; перевірка неможлива (збірка розробника?)." } },
            { "launcher.repair_from_zip", new[] { "Repair from ZIP...", "Восстановить из ZIP...", "Відновити з ZIP..." } },
            { "launcher.repaired", new[] { "{0} file(s) restored.", "Восстановлено файлов: {0}.", "Відновлено файлів: {0}." } },
            { "launcher.running", new[] { "Game is running...", "Игра запущена...", "Гра запущена..." } },
            { "launcher.status_ready", new[] { "Ready to play", "Готово к игре", "Готово до гри" } },
            { "launcher.sys_os", new[] { "Operating system", "Операционная система", "Операційна система" } },
            { "launcher.sys_net", new[] { ".NET Framework", ".NET Framework", ".NET Framework" } },
            { "launcher.sys_cpu", new[] { "Processor", "Процессор", "Процесор" } },
            { "launcher.sys_ram", new[] { "Memory", "Память", "Пам'ять" } },
            { "launcher.sys_gpu", new[] { "Graphics card", "Видеокарта", "Відеокарта" } },
            { "launcher.sys_gl", new[] { "OpenGL 3.3 driver", "Драйвер OpenGL 3.3", "Драйвер OpenGL 3.3" } },
            { "launcher.sys_disk", new[] { "Free disk space", "Свободное место", "Вільне місце" } },
            { "launcher.sys_files", new[] { "Game files", "Файлы игры", "Файли гри" } },
            { "launcher.sys_ok", new[] { "OK", "OK", "OK" } },
            { "launcher.sys_warn", new[] { "Warning", "Внимание", "Увага" } },
            { "launcher.sys_fail", new[] { "Problem", "Проблема", "Проблема" } },
            { "launcher.sys_gl_note", new[] { "The game needs a graphics driver with OpenGL 3.3. Update your GPU driver if the game does not start.", "Игре нужен драйвер с OpenGL 3.3. Обновите драйвер видеокарты, если игра не запускается.", "Грі потрібен драйвер з OpenGL 3.3. Оновіть драйвер відеокарти, якщо гра не запускається." } },
            { "launcher.recommended", new[] { "Recommended preset for this PC: {0}", "Рекомендуемый пресет для этого ПК: {0}", "Рекомендований пресет для цього ПК: {0}" } },
            { "launcher.exit_code", new[] { "The game closed with an error (code {0}). See the log: {1}", "Игра закрылась с ошибкой (код {0}). Журнал: {1}", "Гра закрилася з помилкою (код {0}). Журнал: {1}" } },
            { "launcher.open_logs", new[] { "Open data folder", "Открыть папку данных", "Відкрити теку даних" } },
            { "launcher.setup_done", new[] { "Setup complete! Press PLAY to start.", "Настройка завершена! Нажмите ИГРАТЬ.", "Налаштування завершено! Натисніть ГРАТИ." } },
        };
    }
}
