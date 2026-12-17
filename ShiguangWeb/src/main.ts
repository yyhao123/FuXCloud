import { createSSRApp } from 'vue'
import App from './App.vue'
import { createAppRouter } from './router'
import './styles.css'

const app = createSSRApp(App)
app.use(createAppRouter())
app.mount('#app')
