import type { AccessTexts } from './EnglishAccess';

/** Contains the Uzbek words of the access page. */
export const UzbekAccess: AccessTexts = {
  title: 'Joriy seans',
  operator: "Siz SCFD operatorisiz: umumiy manbalar va konveyerlarni o'zgartira olasiz.",
  subscriber: "Siz obunachi nomidan ishlaysiz: yig'ishni operatorlar boshqaradi, qolgani huquqlaringizga bog'liq.",
  unknown: 'Konsol huquqlaringizni bilmaydi, shuning uchun har bir amalni server tekshiradi.',
  can: 'Sizga ruxsat berilgan',
  allowed: 'Ruxsat berilgan',
  nothing: "Hozircha hech narsa yo'q.",
  cannot: 'Sizga ruxsat berilmagan',
  denied: 'Ruxsat berilmagan',
  permissions: {
    'pipelines:read': "Manbalar, ularning bo'limlari va yig'ishlarini ko'rish",
    'pipelines:run': "Yig'ishni ishga tushirish va bekor qilish",
    'pipelines:manage': "Qaysi bo'limlar qanchalik tez-tez yig'ilishini belgilash",
    'posts:read': "Yig'ilgan postlarni o'qish",
    'sources:manage': 'Manbalarni nomlash va noshirlarga biriktirish',
    'subscriptions:manage': "Obunachini bo'limga obuna qilish",
    'events:read': "Obuna bo'yicha hodisalarni olish",
    'tenants:manage': "Obunachilar qo'shish",
  },
};
