import type { AccessTexts } from './EnglishAccess';

/** Contains the Russian words of the access page. */
export const RussianAccess: AccessTexts = {
  title: 'Текущий сеанс',
  operator: 'Вы оператор SCFD и можете менять общий набор источников и конвейеров.',
  subscriber: 'Вы работаете от имени подписчика: сборами управляют операторы, остальное зависит от ваших прав.',
  unknown: 'Консоль не знает ваших прав, поэтому каждое действие проверяет сервер.',
  can: 'Вам доступно',
  allowed: 'Разрешено',
  nothing: 'Пока ничего.',
  cannot: 'Вам недоступно',
  denied: 'Не разрешено',
  permissions: {
    'pipelines:read': 'Просмотр источников, их разделов и сборов',
    'pipelines:run': 'Запуск и отмена сборов',
    'pipelines:manage': 'Выбор разделов и частоты их сбора',
    'posts:read': 'Чтение собранных публикаций',
    'sources:manage': 'Названия источников и их распределение по издателям',
    'subscriptions:manage': 'Оформление подписок на разделы',
    'events:read': 'Получение событий по подписке',
    'tenants:manage': 'Добавление подписчиков',
  },
};
