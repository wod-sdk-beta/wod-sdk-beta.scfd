import { UzbekDemo } from './UzbekDemo';
import type { ShellTexts } from './EnglishShell';

/** Contains the Uzbek words of the app around the console's panels. */
export const UzbekShell: ShellTexts = {
  pages: {
    home: { title: 'Bosh sahifa', description: "Ish maydonining holati: yig'ishlar, xatolar va yetkazish." },
    sources: {
      title: 'Manbalar',
      description:
        "Biz o'qiy oladigan manbalar, noshirlar bo'yicha. Bo'limlari va postlarini ko'rish uchun birini oching.",
    },
    available: {
      title: 'Mavjud manbalar',
      description: "Ro'yxatdagi manbani yoqsangiz, bu server uning postlarini yig'a boshlaydi.",
    },
    pipelines: {
      title: 'Konveyerlar',
      description: "Ishga tushirishlarni kuzating, bosqichlarini ko'rish uchun konveyerni oching.",
    },
    subjects: {
      title: 'Obyektlar',
      description: "Postlarda tilga olingan tadbirlar va e'lonlar, yillar va manbalar bo'yicha.",
    },
    subscribers: {
      title: 'Obunachilar',
      description: "Postlarni oladigan mahsulotlar va ularning har biri nimaga obuna bo'lgani.",
    },
    access: { title: 'Kirish huquqi', description: "Bu seansda nimalar mumkin va qaysi ish maydonlari ko'rinadi." },
    media: { title: 'Rasmlar', description: "Yangi postlarning rasmlari saqlanadigan o'lchamlar." },
  },
  source: 'Manba',
  posts: 'Postlar',
  post: 'Post',
  processed: 'Qayta ishlangan',
  processedPost: 'Qayta ishlangan post',
  runs: 'Ishga tushirishlar',
  runAudit: 'Ishga tushirish jurnali',
  settings: 'Sozlamalar',
  pipelines: 'Konveyerlar',
  pipeline: 'Konveyer',
  stage: 'Bosqich',
  canvas: 'Sxema',
  overview: 'Umumiy',
  logs: 'Jurnal',
  discoveries: 'Topilmalar',
  subject: 'Obyekt',
  nav: {
    label: 'Konsol',
    collect: "Yig'ish",
    deliver: 'Yetkazish',
    system: 'Tizim',
    home: 'SCFD, bosh sahifaga',
    sourcesShort: 'Manbalar',
    more: 'Yana',
    phone: "Konsol bo'limlari",
    trail: "Yo'l",
    openSource: 'Joriy manba',
    otherPublisher: 'Boshqalar',
    allSourcesOf: (publisher) => `${publisher}: barcha manbalari`,
    openStage: (stage, section) => `${section}: «${stage}» konveyerini ochish`,
    openPipelines: (section) => `${section}: konveyerlarini ochish`,
    stagePipeline: (stage) => `«${stage}» konveyeri`,
  },
  view: { label: "Ko'rinish", cards: 'Kartochkalar', rows: 'Qatorlar' },
  account: {
    demoName: 'Demo operatori',
    demo: "Bu varaqdagi ma'lumotlar o'ylab topilgan",
    operator: 'SCFD operatori',
    member: 'Obunachi vakili',
    apiKey: 'API kaliti orqali ulangan',
    disconnect: 'Ulanishni uzish',
    unnamed: 'Tizimga kirilgan',
  },
  versions: { console: 'Konsol', api: 'API', appVersion: 'Ilova versiyasi', apiVersion: 'API versiyasi' },
  session: {
    loading: 'Ish maydoni yuklanmoqda…',
    again: 'Qayta urinish',
    ended: 'Seans tugadi. Qaytadan kiring.',
    notVerified: "Seansni tekshirib bo'lmadi. Qayta urinib ko'ring.",
    noAccess:
      'Hisobingizga bu ish maydoniga kirish huquqi berilmagan. Tashkilotingiz administratoriga murojaat qiling.',
    signOutFailed: "Tizimdan chiqib bo'lmadi. Qayta urinib ko'ring.",
    languageNotLoaded: "Tilni yuklab bo'lmadi. Sahifani yangilab, qayta urinib ko'ring.",
  },
  demoServer: UzbekDemo,
  demo: {
    label: 'Demo rejimi',
    notice: "Demo · bu varaqdagi ma'lumotlar o'ylab topilgan · server va manbalarga ulanmagan",
    reset: 'Demoni tiklash',
  },
};
