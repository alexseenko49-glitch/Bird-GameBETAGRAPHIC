using System.Collections.Generic;

namespace BirdGame.Common
{
    /// <summary>
    /// String tables for English, Russian and Ukrainian. Usage: Localization.T("menu.play").
    /// Missing keys fall back to English, then to the key itself (so gaps are visible, never crash).
    /// To add a string: add one line with all three translations to the table of the file you own:
    ///   Localization.cs (Lead + strings from BETA GRAPHICS), Localization.Gameplay.cs (Code agent),
    ///   Localization.Graphics.cs (Graphics agent), Localization.World.cs (3D Model agent).
    /// A key must exist in exactly one table (a unit test checks this).
    /// </summary>
    public static partial class Localization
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

        static Dictionary<string, string[]> _table;
        static readonly object _tableLock = new object();

        /// <summary>key -> { en, ru, uk }: all owner tables merged (built on first use).</summary>
        static Dictionary<string, string[]> Table
        {
            get
            {
                if (_table != null) return _table;
                lock (_tableLock)
                {
                    if (_table == null)
                    {
                        var t = new Dictionary<string, string[]>();
                        foreach (var part in AllTables())
                            foreach (var kv in part.Value) t[kv.Key] = kv.Value;
                        _table = t;
                    }
                    return _table;
                }
            }
        }

        /// <summary>Every owner table by name (used by the merge and by the duplicate-key unit test).</summary>
        public static IEnumerable<KeyValuePair<string, Dictionary<string, string[]>>> AllTables()
        {
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("base", BaseTable());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("gameplay", GameplayTable());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("graphics", GraphicsTable());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("world", WorldTable());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("ranked", RankedTable());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("birds03", Birds03Table());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("maps05", Maps05Table());
            yield return new KeyValuePair<string, Dictionary<string, string[]>>("mobile", MobileTable());
        }

        static Dictionary<string, string[]> BaseTable() { return new Dictionary<string, string[]>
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
            { "stat.hp", new[] { "Health", "Здоровье", "Здоров'я" } },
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
            { "chat.local_only", new[] { "Local Mode: chat stays on this PC. Join or host a server (MULTIPLAYER) to talk to other players.", "Локальный режим: чат остаётся на этом ПК. Чтобы общаться с другими игроками, зайдите на сервер или создайте свой (МУЛЬТИПЛЕЕР).", "Локальний режим: чат лишається на цьому ПК. Щоб спілкуватися з іншими гравцями, зайдіть на сервер або створіть свій (МУЛЬТИПЛЕЄР)." } },

            // ---------------- Shop ----------------
            { "shop.title", new[] { "SHOP", "МАГАЗИН", "МАГАЗИН" } },
            { "shop.balance", new[] { "Balance", "Баланс", "Баланс" } },
            { "shop.buy", new[] { "BUY", "КУПИТЬ", "КУПИТИ" } },
            { "shop.owned", new[] { "OWNED", "КУПЛЕНО", "ПРИДБАНО" } },
            { "shop.equip", new[] { "EQUIP", "НАДЕТЬ", "ОДЯГНУТИ" } },
            { "shop.equipped", new[] { "EQUIPPED", "НАДЕТО", "ОДЯГНЕНО" } },
            { "shop.unequip", new[] { "UNEQUIP", "СНЯТЬ", "ЗНЯТИ" } },
            { "shop.confirm", new[] { "Buy {0} for {1} diamonds?", "Купить «{0}» за {1} алмазов?", "Купити «{0}» за {1} діамантів?" } },
            { "shop.not_enough", new[] { "Not enough diamonds.", "Недостаточно алмазов.", "Недостатньо діамантів." } },
            { "shop.cosmetic_only", new[] { "Cosmetic items only. No real-money purchases in the beta.", "Только косметика. В бете нет покупок за реальные деньги.", "Лише косметика. У беті немає покупок за реальні гроші." } },
            { "shop.cat_colors", new[] { "Feather colors", "Цвета перьев", "Кольори пір'я" } },
            { "shop.cat_accessories", new[] { "Accessories", "Аксессуары", "Аксесуари" } },
            { "shop.for_bird", new[] { "Preview on", "Примерка на", "Приміряти на" } },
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
            { "set.super", new[] { "Super", "Супер", "Супер" } },
            { "set.extreme", new[] { "Extreme", "Экстрим", "Екстрим" } },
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

            // ---------------- Gameplay (Code agent) ----------------
            { "bird.parrot.desc", new[] { "A clever, colourful all-rounder. Good at flying and walking, and great with other birds.", "Умный и яркий универсал. Хорошо летает и ходит, отлично ладит с другими птицами.", "Розумний і яскравий універсал. Добре літає й ходить, чудово ладнає з іншими птахами." } },
            { "bird.hummingbird.desc", new[] { "Tiny and lightning fast. Turns on the spot and can hover, but gets hungry quickly and is fragile.", "Крошечная и молниеносная. Разворачивается на месте и зависает в воздухе, но быстро голодает и хрупкая.", "Крихітна й блискавична. Розвертається на місці та зависає в повітрі, але швидко голодніє і тендітна." } },
            { "bird.eagle.desc", new[] { "A powerful glider with huge speed in the air. Climbs slowly and needs wide turns.", "Мощный планер с огромной скоростью в воздухе. Медленно набирает высоту и делает широкие развороты.", "Потужний планер з величезною швидкістю в повітрі. Повільно набирає висоту й робить широкі розвороти." } },
            { "bird.raven.desc", new[] { "Smart and balanced. Finds more food and slips past other birds unnoticed.", "Умный и сбалансированный. Находит больше еды и незаметно проскальзывает мимо других птиц.", "Розумний і збалансований. Знаходить більше їжі та непомітно прослизає повз інших птахів." } },
            { "bird.ostrich.desc", new[] { "Cannot fly, but runs faster than anyone, jumps high and is very tough.", "Не умеет летать, но бегает быстрее всех, высоко прыгает и очень вынослив.", "Не вміє літати, але бігає найшвидше, високо стрибає і дуже витривалий." } },
            { "bird.pigeon.desc", new[] { "Steady and efficient. Needs less food and water and flies cheaply.", "Надёжный и экономный. Нужно меньше еды и воды, полёт отнимает мало сил.", "Надійний і економний. Потребує менше їжі та води, політ забирає мало сил." } },
            { "passive.mimicry.desc", new[] { "Other birds are less likely to flee, and your calls make them curious.", "Другие птицы реже улетают, а ваш зов вызывает у них любопытство.", "Інші птахи рідше відлітають, а ваш поклик викликає в них цікавість." } },
            { "passive.lightweight_wings.desc", new[] { "Flapping costs very little stamina and you can hover in place.", "Взмахи почти не тратят выносливость, можно зависать на месте.", "Змахи майже не витрачають витривалість, можна зависати на місці." } },
            { "passive.sharp_sight.desc", new[] { "Nearby food and items are highlighted and marked on the HUD from far away.", "Еда и предметы подсвечиваются и отмечаются на экране издалека.", "Їжа та предмети підсвічуються й позначаються на екрані здалеку." } },
            { "passive.cunning.desc", new[] { "Sometimes finds an extra item, and food fills you up 25% more.", "Иногда находит лишний предмет, а еда насыщает на 25% больше.", "Іноді знаходить зайвий предмет, а їжа насичує на 25% більше." } },
            { "passive.powerful_legs.desc", new[] { "Very fast on the ground, jumps high and recovers stamina while walking.", "Очень быстр на земле, высоко прыгает и восстанавливает силы при ходьбе.", "Дуже швидкий на землі, високо стрибає та відновлює сили під час ходьби." } },
            { "passive.urban_habit.desc", new[] { "Hunger and thirst drain slower, and seeds are 50% more filling.", "Голод и жажда растут медленнее, а семена насыщают на 50% больше.", "Голод і спрага зростають повільніше, а насіння насичує на 50% більше." } },
            { "ability.echo_call.desc", new[] { "A loud call that attracts nearby birds to you for 8 seconds.", "Громкий зов, который на 8 секунд привлекает птиц поблизости.", "Гучний поклик, що на 8 секунд приваблює птахів поблизу." } },
            { "ability.quick_dash.desc", new[] { "A rapid burst of speed in the direction you are moving.", "Резкий рывок в направлении движения.", "Різкий ривок у напрямку руху." } },
            { "ability.sky_dive.desc", new[] { "Dive steeply at great speed. Pull up (Space) for a speed boost.", "Крутое пике на огромной скорости. Выход из пике (Пробел) даёт ускорение.", "Круте піке на величезній швидкості. Вихід з піке (Пробіл) дає прискорення." } },
            { "ability.shadow_flight.desc", new[] { "For 8 seconds other birds barely notice you.", "8 секунд другие птицы почти не замечают вас.", "8 секунд інші птахи майже не помічають вас." } },
            { "ability.power_sprint.desc", new[] { "5 seconds of huge running speed without stamina cost.", "5 секунд огромной скорости бега без траты выносливости.", "5 секунд величезної швидкості бігу без витрати витривалості." } },
            { "ability.air_brake.desc", new[] { "Stop sharply in mid-air and instantly turn where you look.", "Резко остановиться в воздухе и мгновенно развернуться, куда смотрите.", "Різко зупинитися в повітрі й миттєво розвернутися, куди дивитеся." } },
            { "select.stat_speed", new[] { "Speed", "Скорость", "Швидкість" } },
            { "select.stat_flight", new[] { "Flight", "Полёт", "Політ" } },
            { "select.stat_stamina", new[] { "Stamina", "Выносливость", "Витривалість" } },
            { "select.stat_toughness", new[] { "Toughness", "Стойкость", "Стійкість" } },
            { "select.cooldown", new[] { "Cooldown: {0} s", "Перезарядка: {0} с", "Перезаряджання: {0} с" } },
            { "select.drag_hint", new[] { "Drag to rotate  •  ← → to switch", "Тяните, чтобы вращать  •  ← → — сменить", "Тягніть, щоб обертати  •  ← → — змінити" } },
            { "select.ground", new[] { "RUNNER", "БЕГУН", "БІГУН" } },
            { "select.swimmer", new[] { "SWIMMER", "ПЛОВЕЦ", "ПЛАВЕЦЬ" } },
            { "net.server_id", new[] { "Server ID: {0}", "ID сервера: {0}", "ID сервера: {0}" } },
            { "net.id_short", new[] { "ID {0}", "ID {0}", "ID {0}" } },
            { "net.id_share", new[] { "Server ID: {0} — friends on your network can type it in Direct connect.", "ID сервера: {0} — друзья в вашей сети могут ввести его в «Прямое подключение».", "ID сервера: {0} — друзі у вашій мережі можуть ввести його в «Пряме підключення»." } },
            { "net.id_searching", new[] { "Looking for server {0}...", "Ищем сервер {0}...", "Шукаємо сервер {0}..." } },
            { "net.id_not_found", new[] { "No server with ID {0} on your network", "Сервер с ID {0} в вашей сети не найден", "Сервер з ID {0} у вашій мережі не знайдено" } },
            { "local.save_info", new[] { "{0}  •  Day {1}  •  {2}", "{0}  •  День {1}  •  {2}", "{0}  •  День {1}  •  {2}" } },
            { "local.no_save", new[] { "No saved game yet", "Сохранений пока нет", "Збережень поки немає" } },
            { "local.offline_note", new[] { "Local Mode runs entirely on this PC. Progress is saved automatically.", "Локальный режим работает полностью на этом ПК. Прогресс сохраняется автоматически.", "Локальний режим працює повністю на цьому ПК. Прогрес зберігається автоматично." } },
            { "local.overwrite_warning", new[] { "Starting a new game will replace your saved game when it is next saved. Continue?", "Новая игра заменит ваше сохранение при следующем сохранении. Продолжить?", "Нова гра замінить ваше збереження під час наступного збереження. Продовжити?" } },
            { "menu.quit_to_menu", new[] { "QUIT TO MENU", "ВЫЙТИ В МЕНЮ", "ВИЙТИ В МЕНЮ" } },
            { "hud.day", new[] { "Day {0}", "День {0}", "День {0}" } },
            { "hud.n", new[] { "N", "С", "Пн" } },
            { "hud.e", new[] { "E", "В", "Сх" } },
            { "hud.s", new[] { "S", "Ю", "Пд" } },
            { "hud.w", new[] { "W", "З", "Зх" } },
            { "hud.warm", new[] { "Warm", "Тепло", "Тепло" } },
            { "hud.cool", new[] { "Cool", "Прохладно", "Прохолодно" } },
            { "hud.cold_short", new[] { "Cold", "Холодно", "Холодно" } },
            { "hud.freezing", new[] { "Freezing", "Мороз", "Мороз" } },
            { "hud.tired", new[] { "Exhausted", "Нет сил", "Немає сил" } },
            { "hud.exhausted", new[] { "Exhausted! Glide or land to recover stamina.", "Нет сил! Планируйте или приземлитесь, чтобы отдохнуть.", "Немає сил! Плануйте або приземліться, щоб відпочити." } },
            { "hud.ability_cooldown", new[] { "Ability is recharging.", "Способность перезаряжается.", "Здібність перезаряджається." } },
            { "hud.ability_needs_air", new[] { "This ability works only in flight.", "Эта способность работает только в полёте.", "Ця здібність працює лише в польоті." } },
            { "hud.ability_needs_ground", new[] { "This ability works only on the ground.", "Эта способность работает только на земле.", "Ця здібність працює лише на землі." } },
            { "hud.achievement", new[] { "Achievement unlocked: {0}", "Достижение получено: {0}", "Досягнення отримано: {0}" } },
            { "hud.reward_added", new[] { "+{0} (reward added to your Shop balance)", "+{0} (награда добавлена на баланс магазина)", "+{0} (нагороду додано на баланс магазину)" } },
            { "hud.discovered", new[] { "Discovered: {0}", "Открыто: {0}", "Відкрито: {0}" } },
            { "hud.nightfall", new[] { "Night falls", "Наступает ночь", "Настає ніч" } },
            { "hud.nightfall_sub", new[] { "It gets colder. Stay near the forest and keep fed.", "Становится холоднее. Держитесь у леса и не голодайте.", "Стає холодніше. Тримайтеся лісу й не голодуйте." } },
            { "hud.sunrise", new[] { "You survived the night!", "Вы пережили ночь!", "Ви пережили ніч!" } },
            { "hud.press_e_ice", new[] { "[E] Peck the ice for water", "[E] Клевать лёд, чтобы напиться", "[E] Дзьобати лід, щоб напитися" } },
            { "hud.cunning_bonus", new[] { "Cunning: found an extra one!", "Хитрость: нашли ещё один!", "Хитрість: знайшли ще один!" } },
            { "hud.inventory_full", new[] { "Inventory is full.", "Инвентарь полон.", "Інвентар заповнений." } },
            { "hud.feathers_info", new[] { "Feathers are collectibles and count towards achievements.", "Перья — коллекционные предметы для достижений.", "Пір'я — колекційні предмети для досягнень." } },
            { "hud.mic_disabled", new[] { "Microphone is off. Enable it in Settings > Audio.", "Микрофон выключен. Включите его в Настройки > Звук.", "Мікрофон вимкнено. Увімкніть його в Налаштування > Звук." } },
            { "hud.mic_error", new[] { "Microphone unavailable", "Микрофон недоступен", "Мікрофон недоступний" } },
            { "hud.respawned", new[] { "You are back at your nest.", "Вы снова у своего гнезда.", "Ви знову біля свого гнізда." } },
            { "hud.items_lost", new[] { "{0} item(s) were lost.", "Потеряно предметов: {0}.", "Втрачено предметів: {0}." } },
            { "hud.controls_hint", new[] { "WASD move • Mouse look • Space take off / flap • Ctrl descend • Shift sprint / boost • Q ability • E eat / drink • F call • Tab inventory • T chat • V voice • Esc pause", "WASD движение • Мышь обзор • Пробел взлёт / взмах • Ctrl снижение • Shift бег / ускорение • Q способность • E есть / пить • F зов • Tab инвентарь • T чат • V голос • Esc пауза", "WASD рух • Миша огляд • Пробіл зліт / змах • Ctrl зниження • Shift біг / прискорення • Q здібність • E їсти / пити • F поклик • Tab інвентар • T чат • V голос • Esc пауза" } },
            { "hud.controls_hint_ground", new[] { "WASD move • Mouse look • Space jump • Shift sprint • Q ability • E eat / drink • F call • Tab inventory • T chat • V voice • Esc pause", "WASD движение • Мышь обзор • Пробел прыжок • Shift бег • Q способность • E есть / пить • F зов • Tab инвентарь • T чат • V голос • Esc пауза", "WASD рух • Миша огляд • Пробіл стрибок • Shift біг • Q здібність • E їсти / пити • F поклик • Tab інвентар • T чат • V голос • Esc пауза" } },
            { "death.starvation", new[] { "Your bird starved.", "Ваша птица умерла от голода.", "Ваш птах помер від голоду." } },
            { "death.dehydration", new[] { "Your bird died of thirst.", "Ваша птица умерла от жажды.", "Ваш птах помер від спраги." } },
            { "death.cold", new[] { "Your bird froze in the cold.", "Ваша птица замёрзла.", "Ваш птах замерз." } },
            { "death.impact", new[] { "Your bird was badly hurt.", "Ваша птица сильно ранена.", "Ваш птах тяжко поранений." } },
            { "death.penalty", new[] { "Half of your food and water items will be lost. Feathers are kept.", "Половина еды и воды будет потеряна. Перья сохранятся.", "Половину їжі та води буде втрачено. Пір'я збережеться." } },
            { "inv.empty_hint", new[] { "Your inventory is empty. Press E near items to pick them up.", "Инвентарь пуст. Нажмите E рядом с предметом, чтобы подобрать.", "Інвентар порожній. Натисніть E біля предмета, щоб підібрати." } },
            { "inv.close_hint", new[] { "Tab / Esc to close", "Tab / Esc — закрыть", "Tab / Esc — закрити" } },
            { "inv.feathers_effect", new[] { "collectible (achievements)", "коллекция (достижения)", "колекція (досягнення)" } },
            { "chat.placeholder", new[] { "Type a message...", "Введите сообщение...", "Введіть повідомлення..." } },
            { "pause.autosave", new[] { "The game autosaves every {0} minutes.", "Игра автоматически сохраняется каждые {0} мин.", "Гра автоматично зберігається кожні {0} хв." } },
            { "pause.move", new[] { "Move", "Движение", "Рух" } },
            { "pause.controls", new[] { "CONTROLS", "УПРАВЛЕНИЕ", "КЕРУВАННЯ" } },
            { "pause.mouse", new[] { "Mouse: look / steer  •  Wheel: zoom  •  F3: FPS", "Мышь: обзор / руль  •  Колесо: зум  •  F3: FPS", "Миша: огляд / кермо  •  Коліщатко: зум  •  F3: FPS" } },
            { "set.saved", new[] { "Settings saved", "Настройки сохранены", "Налаштування збережено" } },
            { "set.window_apply_hint", new[] { "Press APPLY to change the window size / mode.", "Нажмите ПРИМЕНИТЬ, чтобы изменить окно.", "Натисніть ЗАСТОСУВАТИ, щоб змінити вікно." } },
            { "set.mic_default", new[] { "System default", "По умолчанию", "За замовчуванням" } },
            { "set.mic_level", new[] { "Input level", "Уровень сигнала", "Рівень сигналу" } },
            { "set.mic_disabled", new[] { "Microphone is disabled.", "Микрофон выключен.", "Мікрофон вимкнено." } },
            { "set.mic_listening", new[] { "Listening (local only)", "Слушаем (только локально)", "Слухаємо (лише локально)" } },
            { "set.privacy_title", new[] { "Privacy", "Конфиденциальность", "Конфіденційність" } },
            { "set.voice_chat_note", new[] { "Hold V in the game: wild birds react to your voice. There is no voice chat with other players in this beta.", "Удерживайте V в игре: дикие птицы реагируют на голос. Голосового чата с игроками в бете нет.", "Утримуйте V у грі: дикі птахи реагують на голос. Голосового чату з гравцями в беті немає." } },
            { "set.language_hint", new[] { "The language changes immediately.", "Язык меняется сразу.", "Мова змінюється одразу." } },
            { "shop.cat_challenges", new[] { "Challenges", "Испытания", "Випробування" } },
            { "shop.confirm_title", new[] { "CONFIRM PURCHASE", "ПОДТВЕРЖДЕНИЕ", "ПІДТВЕРДЖЕННЯ" } },
            { "shop.after_purchase", new[] { "Balance after purchase: {0}", "Баланс после покупки: {0}", "Баланс після покупки: {0}" } },
            { "shop.purchased", new[] { "{0} purchased and equipped!", "{0}: куплено и надето!", "{0}: придбано й одягнено!" } },
            { "shop.item.color_golden", new[] { "Golden", "Золотой", "Золотий" } },
            { "shop.item.color_arctic_white", new[] { "Arctic White", "Арктический белый", "Арктичний білий" } },
            { "shop.item.color_midnight", new[] { "Midnight", "Полночь", "Опівніч" } },
            { "shop.item.color_crimson", new[] { "Crimson", "Багровый", "Багряний" } },
            { "shop.item.color_emerald", new[] { "Emerald", "Изумрудный", "Смарагдовий" } },
            { "shop.item.color_sunset", new[] { "Sunset", "Закат", "Захід сонця" } },
            { "shop.item.color_ocean_blue", new[] { "Ocean Blue", "Морская синева", "Морська синява" } },
            { "shop.item.color_rose", new[] { "Rose", "Розовый", "Рожевий" } },
            { "shop.item.acc_top_hat", new[] { "Top Hat", "Цилиндр", "Циліндр" } },
            { "shop.item.acc_crown", new[] { "Crown", "Корона", "Корона" } },
            { "shop.item.acc_scarf", new[] { "Scarf", "Шарф", "Шарф" } },
            { "shop.item.acc_sunglasses", new[] { "Sunglasses", "Солнцезащитные очки", "Сонцезахисні окуляри" } },
            { "shop.item.acc_bow_tie", new[] { "Bow Tie", "Галстук-бабочка", "Краватка-метелик" } },
            { "shop.item.acc_flower", new[] { "Flower", "Цветок", "Квітка" } },
            { "shop.item.acc_headphones", new[] { "Headphones", "Наушники", "Навушники" } },
            { "shop.item.acc_party_hat", new[] { "Party Hat", "Праздничный колпак", "Святковий ковпак" } },
            { "ach.first_flight", new[] { "First Flight", "Первый полёт", "Перший політ" } },
            { "ach.first_flight.desc", new[] { "Take off for the first time.", "Взлетите в первый раз.", "Злетіть уперше." } },
            { "ach.feathers_10", new[] { "Feather Collector", "Собиратель перьев", "Збирач пір'я" } },
            { "ach.feathers_10.desc", new[] { "Collect 10 feathers.", "Соберите 10 перьев.", "Зберіть 10 пір'їн." } },
            { "ach.explorer", new[] { "Explorer", "Исследователь", "Дослідник" } },
            { "ach.explorer.desc", new[] { "Visit the Forest, Winter and Plains regions.", "Посетите Лес, Зиму и Равнины.", "Відвідайте Ліс, Зиму та Рівнини." } },
            { "ach.survive_night", new[] { "Night Owl", "Ночная птица", "Нічний птах" } },
            { "ach.survive_night.desc", new[] { "Survive a whole night.", "Переживите целую ночь.", "Переживіть цілу ніч." } },
            { "ach.ability_10", new[] { "Skilled", "Мастер", "Майстер" } },
            { "ach.ability_10.desc", new[] { "Use your ability 10 times.", "Используйте способность 10 раз.", "Використайте здібність 10 разів." } },
            { "ach.frozen_lake_drink", new[] { "Ice Cold", "Ледяная вода", "Крижана вода" } },
            { "ach.frozen_lake_drink.desc", new[] { "Drink from the frozen lake.", "Попейте из замёрзшего озера.", "Попийте із замерзлого озера." } },
            { "ach.forager", new[] { "Forager", "Собиратель", "Збирач" } },
            { "ach.forager.desc", new[] { "Eat 25 pieces of food.", "Съешьте 25 порций еды.", "З'їжте 25 порцій їжі." } },
            { "ach.long_flight", new[] { "Long Haul", "Дальний перелёт", "Далекий переліт" } },
            { "ach.long_flight.desc", new[] { "Fly a total of 2000 m.", "Пролетите в сумме 2000 м.", "Пролетіть загалом 2000 м." } },
            { "ach.bird_friend", new[] { "Bird Friend", "Друг птиц", "Друг птахів" } },
            { "ach.bird_friend.desc", new[] { "Get 5 answers from wild birds to your calls or voice.", "Получите 5 ответов диких птиц на ваш зов или голос.", "Отримайте 5 відповідей диких птахів на ваш поклик чи голос." } },
            { "ach.high_flyer", new[] { "High Flyer", "Высотник", "Висотник" } },
            { "ach.high_flyer.desc", new[] { "Fly 150 m above the ground.", "Поднимитесь на 150 м над землёй.", "Підніміться на 150 м над землею." } },

            // ---------------- Launcher ----------------
            { "launcher.title", new[] { "BIRD GAME 1 LAUNCHER", "BIRD GAME 1 LAUNCHER", "BIRD GAME 1 LAUNCHER" } },
            { "launcher.welcome", new[] { "Welcome to BIRD GAME 1", "Добро пожаловать в BIRD GAME 1", "Ласкаво просимо до BIRD GAME 1" } },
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
            { "launcher.mp_info", new[] { "Multiplayer: join servers on your network from the game's MULTIPLAYER menu, or create your own server (it runs on your PC while you play). Windows may ask to allow BIRD GAME through the firewall.", "Мультиплеер: заходите на серверы в вашей сети через меню МУЛЬТИПЛЕЕР в игре или создайте свой сервер (он работает на вашем ПК, пока вы играете). Windows может попросить разрешить BIRD GAME в брандмауэре.", "Мультиплеєр: заходьте на сервери у вашій мережі через меню МУЛЬТИПЛЕЄР у грі або створіть свій сервер (він працює на вашому ПК, поки ви граєте). Windows може попросити дозволити BIRD GAME у брандмауері." } },
            { "launcher.setup_done", new[] { "Setup complete! Press PLAY to start.", "Настройка завершена! Нажмите ИГРАТЬ.", "Налаштування завершено! Натисніть ГРАТИ." } },
        }; }
    }
}
