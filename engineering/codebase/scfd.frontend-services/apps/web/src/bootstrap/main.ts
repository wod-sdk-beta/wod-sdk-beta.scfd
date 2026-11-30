import { createApp } from 'vue';
import AppRoot from './AppRoot.vue';
import './index.css';
// After index.css, so the theme's custom properties follow the base styles as the sdk's themes.css did.
import 'virtual:scfd-theme.css';
import { createWebRouter } from './router/Routes';

createApp(AppRoot).use(createWebRouter()).mount('#root');
