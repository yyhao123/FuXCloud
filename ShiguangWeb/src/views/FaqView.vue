<script setup lang="ts">
import { onMounted } from 'vue'
import { FAQ, SUPPORT_EMAIL } from '../content'
import CopyButton from '../components/CopyButton.vue'

// 手风琴用原生 details：无 JS 也可展开（视觉稿 §7.1）。
// 锚点直达时自动展开对应条。
onMounted(() => {
  const id = window.location.hash.replace('#', '')
  if (!id) return
  const el = document.getElementById(id)
  if (el instanceof HTMLDetailsElement) {
    el.open = true
    el.scrollIntoView()
  }
})
</script>

<template>
  <div class="container">
    <div class="page-head">
      <h1 class="page-title">常见问题</h1>
      <p class="lead">口令、数据存放、同步状态——如实回答，不绕弯子。</p>
    </div>

    <div>
      <details v-for="item in FAQ" :id="item.id" :key="item.id" class="card faq-item">
        <summary>
          {{ item.question }}
          <svg class="chev" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" aria-hidden="true">
            <path d="M6 9l6 6 6-6" />
          </svg>
        </summary>
        <div class="faq-answer">
          <p v-for="(para, i) in item.answer" :key="i">{{ para }}</p>
        </div>
      </details>
    </div>

    <p style="color: var(--text-2); margin-top: 48px">没找到答案？写信给我们：</p>
    <div class="copy-row">
      <a class="copy-text" :href="`mailto:${SUPPORT_EMAIL}`">{{ SUPPORT_EMAIL }}</a>
      <CopyButton :text="SUPPORT_EMAIL" />
    </div>
  </div>
</template>
