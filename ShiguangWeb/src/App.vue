<script setup lang="ts">
import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { COPYRIGHT, SUPPORT_EMAIL, WEIBO_URL } from './content'
import CopyButton from './components/CopyButton.vue'

const route = useRoute()
const menuOpen = ref(false)

watch(menuOpen, (open) => {
  if (typeof document !== 'undefined') {
    document.body.style.overflow = open ? 'hidden' : ''
  }
})
watch(
  () => route.path,
  () => (menuOpen.value = false),
)
</script>

<template>
  <header class="nav">
    <div class="container nav-inner">
      <router-link to="/" class="brand" aria-label="时光首页">
        <img src="/app-icon.png" alt="" width="32" height="32" />
        <span class="brand-name">时光</span>
        <span class="brand-en">Shiguang</span>
      </router-link>
      <nav class="nav-links" aria-label="主导航">
        <router-link to="/#features">功能</router-link>
        <router-link to="/download">下载</router-link>
        <router-link to="/changelog">更新日志</router-link>
        <router-link to="/faq">常见问题</router-link>
        <router-link to="/about">关于</router-link>
      </nav>
      <router-link v-if="route.path !== '/download'" to="/download" class="btn btn-primary btn-medium">
        下载时光
      </router-link>
      <button
        type="button"
        class="nav-burger"
        aria-label="打开菜单"
        :aria-expanded="menuOpen"
        @click="menuOpen = true"
      >
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" aria-hidden="true">
          <path d="M4 7h16M4 12h16M4 17h16" />
        </svg>
      </button>
    </div>
  </header>

  <div v-if="menuOpen" class="mobile-menu" role="dialog" aria-label="菜单">
    <button type="button" class="mobile-close" aria-label="关闭菜单" @click="menuOpen = false">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" aria-hidden="true">
        <path d="M6 6l12 12M18 6L6 18" />
      </svg>
    </button>
    <router-link to="/#features">功能</router-link>
    <router-link to="/download">下载</router-link>
    <router-link to="/changelog">更新日志</router-link>
    <router-link to="/faq">常见问题</router-link>
    <router-link to="/privacy">隐私说明</router-link>
    <router-link to="/about">关于</router-link>
    <p class="menu-email">反馈邮箱 {{ SUPPORT_EMAIL }}</p>
  </div>

  <main>
    <router-view />
  </main>

  <footer class="footer">
    <div class="container footer-grid">
      <div>
        <div class="footer-brand">
          <img src="/app-icon.png" alt="" width="32" height="32" />
          <span class="brand-name">时光</span>
          <span class="brand-en">Shiguang</span>
        </div>
        <p>装下你的日子。</p>
        <p class="copyright">{{ COPYRIGHT }}</p>
      </div>
      <div>
        <h3>站内</h3>
        <ul>
          <li><router-link to="/download">下载</router-link></li>
          <li><router-link to="/changelog">更新日志</router-link></li>
          <li><router-link to="/faq">常见问题</router-link></li>
          <li><router-link to="/privacy">隐私说明</router-link></li>
          <li><router-link to="/about">关于</router-link></li>
        </ul>
      </div>
      <div>
        <h3>联系</h3>
        <div class="copy-row">
          <a class="copy-text" :href="`mailto:${SUPPORT_EMAIL}`">{{ SUPPORT_EMAIL }}</a>
          <CopyButton :text="SUPPORT_EMAIL" />
        </div>
        <p v-if="WEIBO_URL" class="weibo-row">
          <a :href="WEIBO_URL">官方微博</a>
        </p>
        <p v-else class="weibo-row">
          官方微博 <span class="badge badge-neutral">筹备中</span>
        </p>
      </div>
    </div>
  </footer>
</template>
