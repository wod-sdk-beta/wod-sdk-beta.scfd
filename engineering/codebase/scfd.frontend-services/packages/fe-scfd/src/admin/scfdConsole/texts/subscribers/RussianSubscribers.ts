import { countRussian, russianNoun } from '../../../../to-extract/foundation/i18n/PluralForms';
import type { SubscribersTexts } from './EnglishSubscribers';

/** Contains the Russian words of the subscribers page and of what its actions say. */
export const RussianSubscribers: SubscribersTexts = {
  title: 'Подписчики',
  description: 'Продукты, которые получают публикации.',
  all: 'Все подписчики',
  read: { subscribers: 'Подписчики', subscriptions: 'Подписки', section: 'Раздел', sections: 'Разделы' },
  sectionUnavailable: 'Этот раздел недоступен в текущем рабочем пространстве.',
  loading: 'Загрузка подписчиков…',
  none: 'Подписчиков пока нет.',
  noneInSection: 'На этот раздел никто не подписан.',
  since: (date) => `с\u00a0${date}`,
  statuses: { active: 'активен', suspended: 'приостановлен' },
  register: 'Новый подписчик',
  registerButton: 'Добавить',
  newName: 'Название',
  nameExample: 'events',
  nameNeedsLatin: 'В названии должны быть латинские буквы или цифры.',
  registered: 'Подписчик добавлен.',
  unnamed: 'Подписчик',
  subscriptions: {
    title: 'Подписки',
    description: 'За каким источником и разделом, тегом или ключевым словом следит каждый подписчик.',
    loading: 'Загрузка подписок…',
    none: 'В этом рабочем пространстве нет подписок.',
    noneInSection: 'На этот раздел нет активных подписок.',
    statuses: { active: 'активна', suspended: 'приостановлена', archived: 'в архиве' },
    modes: {
      pull: 'сам забирает публикации',
      webhook: 'получает через вебхук',
      both: 'забирает сам и получает через вебхук',
    },
    selector: (name) => `Выборка · ${name}`,
    selection: 'Выборка публикаций',
    tags: (tags) => `Теги · ${tags}`,
    keywords: (keywords) => `Ключевые слова · ${keywords}`,
    readAt: (ago) => `читали ${ago}`,
    neverRead: 'ещё не читали',
    noneWaiting: 'новых событий нет',
    waiting: (count, hasMore, ago) =>
      (hasMore
        ? `ждут не меньше ${countRussian(count, 'события', 'событий', 'событий')}`
        : `${russianNoun(count, 'ждёт', 'ждут', 'ждут')} ${countRussian(count, 'событие', 'события', 'событий')}`) +
      `, самое раннее пришло ${ago}`,
    onlyTag: (tag) => `только тег ${tag}`,
    only: (filter) => `только ${filter}`,
    sourceGone: 'Источника больше нет в этом рабочем пространстве',
    sectionLoading: 'Загрузка раздела…',
    sectionNotLoaded: 'Не удалось загрузить раздел',
    create: 'Новая подписка',
    createButton: 'Подписать',
    created: 'Подписка создана.',
    subscriber: 'Подписчик',
    source: 'Источник',
    section: 'Раздел',
    choose: 'Выберите',
  },
};
