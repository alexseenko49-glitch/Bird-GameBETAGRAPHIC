using System.Collections.Generic;

namespace BirdGame.Common
{
    public static partial class Localization
    {
        /// <summary>5x5 Ranked / Duel strings: ranks, the ranked screen, the match HUD and the result screen. key -> { en, ru, uk }.</summary>
        static Dictionary<string, string[]> RankedTable() { return new Dictionary<string, string[]>
        {
            // ranks (the tier " II" / " III" is appended in code)
            { "rank.novice", new[] { "Novice", "Новичок", "Новачок" } },
            { "rank.silver", new[] { "Silver", "Сильвер", "Сільвер" } },
            { "rank.gold", new[] { "Gold", "Золото", "Золото" } },
            { "rank.pro", new[] { "Pro League", "Профессиональная Лига", "Професійна Ліга" } },
            { "rank.grandmaster", new[] { "Grandmaster", "Грандмастер", "Грандмайстер" } },
            { "rank.elite", new[] { "Elite League", "Элитная Лига", "Елітна Ліга" } },
            { "rank.elo", new[] { "Elo", "Эло", "Ело" } },
            { "rank.top", new[] { "Highest rank reached!", "Достигнут высший ранг!", "Досягнуто найвищого рангу!" } },
            { "rank.to_next", new[] { "{0} Elo to {1}", "{0} Эло до ранга «{1}»", "{0} Ело до рангу «{1}»" } },
            { "rank.up", new[] { "RANK UP!", "НОВЫЙ РАНГ!", "НОВИЙ РАНГ!" } },
            { "rank.down", new[] { "Rank lost", "Ранг понижен", "Ранг знижено" } },
            // modes / menu
            { "menu.ranked", new[] { "RANKED", "РЕЙТИНГ", "РЕЙТИНГ" } },
            { "mode.free_roam", new[] { "Free roam", "Свободная игра", "Вільна гра" } },
            { "mode.ranked5v5", new[] { "5x5 Ranked", "5x5 Ranked", "5x5 Ranked" } },
            { "mode.duel", new[] { "Duel", "Дуэль", "Дуель" } },
            { "ranked.your_rank", new[] { "YOUR RANK", "ВАШ РАНГ", "ВАШ РАНГ" } },
            { "ranked.record", new[] { "{0}: {1} wins / {2} losses", "{0}: {1} побед / {2} поражений", "{0}: {1} перемог / {2} поразок" } },
            { "ranked.best", new[] { "Best: {0} Elo ({1})", "Лучший: {0} Эло ({1})", "Найкращий: {0} Ело ({1})" } },
            { "ranked.ladder", new[] { "Rank ladder", "Лестница рангов", "Драбина рангів" } },
            { "ranked.desc_5v5", new[] { "You + 4 allies vs 5 enemies, random birds and teams. First team to win 3 rounds wins.", "Вы + 4 союзника против 5 врагов, случайные птицы и команды. Кто первым выиграет 3 раунда — победил.", "Ви + 4 союзники проти 5 ворогів, випадкові птахи та команди. Хто першим виграє 3 раунди — переміг." } },
            { "ranked.desc_duel", new[] { "One on one against a bird that adapts to your Elo. First to 3 rounds.", "Один на один против птицы, которая подстраивается под ваше Эло. До 3 побед в раундах.", "Один на один проти птаха, що підлаштовується під ваше Ело. До 3 перемог у раундах." } },
            { "ranked.elo_5v5", new[] { "Win +30..80 Elo  •  Loss −10..86", "Победа +30..80 Эло  •  Поражение −10..86", "Перемога +30..80 Ело  •  Поразка −10..86" } },
            { "ranked.elo_duel", new[] { "vs NPC: Win +23..60  •  Loss −8..65", "Против NPC: победа +23..60  •  поражение −8..65", "Проти NPC: перемога +23..60  •  поразка −8..65" } },
            { "ranked.play_local", new[] { "PLAY (NPC)", "ИГРАТЬ (NPC)", "ГРАТИ (NPC)" } },
            { "host.mode", new[] { "Mode", "Режим", "Режим" } },
            { "host.mode_note", new[] { "5x5 Ranked: 10 players, Duel: 2 players. PvP is always on; Elo is earned by everyone who plays the match.", "5x5 Ranked: 10 игроков, Дуэль: 2 игрока. PvP всегда включён; Эло получают все участники матча.", "5x5 Ranked: 10 гравців, Дуель: 2 гравці. PvP завжди увімкнено; Ело отримують усі учасники матчу." } },
            // match HUD
            { "match.round", new[] { "ROUND {0}", "РАУНД {0}", "РАУНД {0}" } },
            { "match.fight", new[] { "FIGHT!", "В БОЙ!", "У БІЙ!" } },
            { "match.round_won", new[] { "ROUND WON", "РАУНД ВЫИГРАН", "РАУНД ВИГРАНО" } },
            { "match.round_lost", new[] { "ROUND LOST", "РАУНД ПРОИГРАН", "РАУНД ПРОГРАНО" } },
            { "match.round_draw", new[] { "DRAW — REPLAY", "НИЧЬЯ — ПЕРЕИГРОВКА", "НІЧИЯ — ПЕРЕГРАВАННЯ" } },
            { "match.reason_ko", new[] { "Whole team knocked out", "Вся команда в нокауте", "Уся команда в нокауті" } },
            { "match.reason_time", new[] { "Time is up — more health wins", "Время вышло — побеждает команда с большим здоровьем", "Час вийшов — перемагає команда з більшим здоров'ям" } },
            { "match.reason_tie", new[] { "Time is up — equal health", "Время вышло — здоровье равное", "Час вийшов — здоров'я рівне" } },
            { "match.reason_forfeit", new[] { "The other team left", "Другая команда покинула матч", "Інша команда покинула матч" } },
            { "match.blue", new[] { "BLUE", "СИНИЕ", "СИНІ" } },
            { "match.red", new[] { "RED", "КРАСНЫЕ", "ЧЕРВОНІ" } },
            { "match.you_blue", new[] { "BLUE (YOU)", "СИНИЕ (ВЫ)", "СИНІ (ВИ)" } },
            { "match.you_red", new[] { "RED (YOU)", "КРАСНЫЕ (ВЫ)", "ЧЕРВОНІ (ВИ)" } },
            { "match.waiting", new[] { "LOBBY", "ЛОББИ", "ЛОБІ" } },
            { "match.waiting_host", new[] { "Waiting for the host to start the match…", "Ожидание начала матча от хоста…", "Очікування початку матчу від хоста…" } },
            { "match.host_start_hint", new[] { "Press ENTER to start the match", "Нажмите ENTER, чтобы начать матч", "Натисніть ENTER, щоб почати матч" } },
            { "match.need_players", new[] { "Need at least 1 player per team (blue {0}, red {1})", "Нужно минимум по 1 игроку в команде (синие {0}, красные {1})", "Потрібно щонайменше по 1 гравцю в команді (сині {0}, червоні {1})" } },
            { "match.next_round", new[] { "Next round soon…", "Скоро следующий раунд…", "Незабаром наступний раунд…" } },
            { "match.knocked_out_spectating", new[] { "Knocked out — watching your team", "Нокаут — наблюдаете за командой", "Нокаут — спостерігаєте за командою" } },
            { "match.return_to_arena", new[] { "Arena border!", "Граница арены!", "Межа арени!" } },
            { "match.victory", new[] { "VICTORY", "ПОБЕДА", "ПЕРЕМОГА" } },
            { "match.defeat", new[] { "DEFEAT", "ПОРАЖЕНИЕ", "ПОРАЗКА" } },
            { "match.your_kos", new[] { "Your knockouts: {0}", "Ваши нокауты: {0}", "Ваші нокаути: {0}" } },
            { "match.play_again", new[] { "PLAY AGAIN", "ИГРАТЬ СНОВА", "ГРАТИ ЗНОВУ" } },
            { "match.to_ranked", new[] { "RANKED MENU", "МЕНЮ РЕЙТИНГА", "МЕНЮ РЕЙТИНГУ" } },
            { "match.back_to_lobby", new[] { "BACK TO LOBBY", "В ЛОББИ", "ДО ЛОБІ" } },
            { "match.leave_server", new[] { "LEAVE SERVER", "ПОКИНУТЬ СЕРВЕР", "ПОКИНУТИ СЕРВЕР" } },
            { "match.leave", new[] { "LEAVE MATCH", "ПОКИНУТЬ МАТЧ", "ПОКИНУТИ МАТЧ" } },
            { "match.leave_warning", new[] { "Leaving a running match counts as a loss.", "Выход из идущего матча засчитывается как поражение.", "Вихід із поточного матчу зараховується як поразка." } },
            { "match.lobby_duel", new[] { "Duel server: 1 vs 1, first to 3 rounds. The host starts the match.", "Сервер дуэлей: 1 на 1, до 3 побед в раундах. Матч запускает хост.", "Сервер дуелей: 1 на 1, до 3 перемог у раундах. Матч запускає хост." } },
            { "match.lobby_5v5", new[] { "5x5 Ranked server: teams are balanced automatically, first to 3 rounds. The host starts the match.", "Сервер 5x5 Ranked: команды балансируются автоматически, до 3 побед в раундах. Матч запускает хост.", "Сервер 5x5 Ranked: команди балансуються автоматично, до 3 перемог у раундах. Матч запускає хост." } },
            // achievements
            { "ach.ranked_first_win", new[] { "First Victory", "Первая победа", "Перша перемога" } },
            { "ach.ranked_first_win.desc", new[] { "Win a 5x5 Ranked or Duel match.", "Выиграйте матч 5x5 Ranked или Дуэль.", "Виграйте матч 5x5 Ranked або Дуель." } },
            { "ach.ranked_wins_10", new[] { "Arena Veteran", "Ветеран арены", "Ветеран арени" } },
            { "ach.ranked_wins_10.desc", new[] { "Win 10 ranked matches.", "Выиграйте 10 рейтинговых матчей.", "Виграйте 10 рейтингових матчів." } },
            { "ach.duel_first_win", new[] { "Duelist", "Дуэлянт", "Дуелянт" } },
            { "ach.duel_first_win.desc", new[] { "Win a Duel.", "Выиграйте дуэль.", "Виграйте дуель." } },
            { "ach.rank_gold", new[] { "Golden Feathers", "Золотые перья", "Золоте пір'я" } },
            { "ach.rank_gold.desc", new[] { "Reach the Gold rank (800 Elo).", "Достигните ранга «Золото» (800 Эло).", "Досягніть рангу «Золото» (800 Ело)." } },
        }; }
    }
}
