import { countRussian } from '../../../../to-extract/foundation/i18n/PluralForms';
import type { SharedTexts } from './EnglishShared';

/** Contains the Russian words every page shares; a subject stands before a colon, so nothing has to agree with it. */
export const RussianShared: SharedTexts = {
  retry: 'Повторить',
  retryOf: (what) => `Повторить: ${what}`,
  notLoaded: (what) => `${what}: не удалось загрузить.`,
  notRefreshed: (what) => `${what}: не удалось обновить. Показаны последние загруженные данные.`,
  viewLoading: 'Загрузка…',
  view: 'Эта часть страницы',
  workspaceNotRefreshed: 'Не удалось обновить рабочее пространство.',
  signInAgain: 'Войдите или подключитесь заново, чтобы продолжить.',
  noAnswer: 'Ответ не пришёл, поэтому результат неизвестен. Прежде чем повторить, проверьте, что показано на экране.',
  failures: {
    validation: 'Недопустимое значение.',
    unavailable: 'Сервис сейчас недоступен.',
    unauthorized: 'Войдите, чтобы продолжить.',
    forbidden: 'Недостаточно прав для этого действия.',
    notFound: 'Запись не найдена.',
    conflict: 'Данные успели измениться. Обновите страницу и повторите.',
    cancelled: 'Действие отменено.',
    timeout: 'Сервер не ответил вовремя.',
    unexpected: 'Не удалось выполнить действие.',
  },
  counts: {
    sources: (count) => countRussian(count, 'источник', 'источника', 'источников'),
    sections: (count) => countRussian(count, 'раздел', 'раздела', 'разделов'),
    publishers: (count) => countRussian(count, 'издатель', 'издателя', 'издателей'),
    posts: (count) => countRussian(count, 'публикация', 'публикации', 'публикаций'),
    newPosts: (count) => countRussian(count, 'новая публикация', 'новые публикации', 'новых публикаций'),
    runs: (count) => countRussian(count, 'запуск', 'запуска', 'запусков'),
    failedRuns: (count) => countRussian(count, 'неудачный запуск', 'неудачных запуска', 'неудачных запусков'),
    failures: (count) => countRussian(count, 'ошибка', 'ошибки', 'ошибок'),
    pages: (count) => countRussian(count, 'страница', 'страницы', 'страниц'),
  },
  workerOff: 'Обработчик заданий SCFD на этом сервере выключен.',
  workerOffEffect: 'Сборы в очереди начнутся, когда он заработает.',
  languageNotLoaded: 'Не удалось загрузить язык. Обновите страницу и попробуйте снова.',
};
