import { createApp } from 'vue';
import AppRoot from './AppRoot.vue';
import './index.css';
// After index.css, so the theme's custom properties follow the base styles as the sdk's themes.css did.
import 'virtual:scfd-theme.css';
import { shellLanguage } from '../application/language/ShellLanguage';
import { createWebRouter } from './router/Routes';

// Drawn once the kept language is here, so the page never shows one language and then another.
void shellLanguage.start().then(() => createApp(AppRoot).use(createWebRouter()).mount('#root'));
