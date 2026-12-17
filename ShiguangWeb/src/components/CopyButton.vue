<script setup lang="ts">
import { ref } from 'vue'

// 复制交互（视觉稿 §8.4）：原地反馈，不弹 toast。
const props = defineProps<{ text: string; label?: string }>()
const state = ref<'idle' | 'copied' | 'failed'>('idle')
let timer: ReturnType<typeof setTimeout> | undefined

async function copy() {
  try {
    await navigator.clipboard.writeText(props.text)
    state.value = 'copied'
  } catch {
    state.value = 'failed'
  }
  clearTimeout(timer)
  timer = setTimeout(() => (state.value = 'idle'), 2000)
}
</script>

<template>
  <button type="button" class="copy-btn" :class="{ copied: state === 'copied' }" @click="copy">
    {{ state === 'copied' ? '已复制' : state === 'failed' ? '复制失败，请长按选择' : (label ?? '复制') }}
  </button>
</template>
