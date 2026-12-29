import { countUzbek } from '../../../../to-extract/foundation/i18n/PluralForms';
import type { SharedTexts } from './EnglishShared';

/** Contains the Uzbek words every page shares. */
export const UzbekShared: SharedTexts = {
  retry: 'Qayta urinish',
  retryOf: (what) => `Qayta urinish: ${what}`,
  notLoaded: (what) => `${what}: yuklab bo'lmadi.`,
  notRefreshed: (what) => `${what}: yangilab bo'lmadi. Oxirgi yuklangan ma'lumotlar ko'rsatilgan.`,
  viewLoading: 'Yuklanmoqda…',
  view: 'Sahifaning bu qismi',
  workspaceNotRefreshed: "Ish maydonini yangilab bo'lmadi.",
  signInAgain: 'Davom etish uchun tizimga kiring yoki qayta ulaning.',
  noAnswer: "Javob kelmadi, shuning uchun natija noma'lum. Qayta urinishdan oldin ekrandagi holatni tekshiring.",
  failures: {
    validation: "Qiymat noto'g'ri.",
    unavailable: 'Xizmat hozir ishlamayapti.',
    unauthorized: 'Davom etish uchun tizimga kiring.',
    forbidden: "Bu amal uchun huquqingiz yo'q.",
    notFound: 'Yozuv topilmadi.',
    conflict: "Ma'lumotlar o'zgarib qolgan. Sahifani yangilab, qayta urinib ko'ring.",
    cancelled: 'Amal bekor qilindi.',
    timeout: "Server o'z vaqtida javob bermadi.",
    unexpected: "Amalni bajarib bo'lmadi.",
  },
  counts: {
    sources: (count) => countUzbek(count, 'manba'),
    sections: (count) => countUzbek(count, "bo'lim"),
    publishers: (count) => countUzbek(count, 'noshir'),
    posts: (count) => countUzbek(count, 'post'),
    newPosts: (count) => countUzbek(count, 'yangi post'),
    runs: (count) => countUzbek(count, 'ishga tushirish'),
    failedRuns: (count) => countUzbek(count, 'muvaffaqiyatsiz ishga tushirish'),
    failures: (count) => countUzbek(count, 'xato'),
    pages: (count) => countUzbek(count, 'sahifa'),
  },
  workerOff: "Bu serverda SCFD bajaruvchisi o'chirilgan.",
  workerOffEffect: "Navbatdagi yig'ishlar u ishga tushganda boshlanadi.",
  languageNotLoaded: "Tilni yuklab bo'lmadi. Sahifani yangilab, qayta urinib ko'ring.",
};
