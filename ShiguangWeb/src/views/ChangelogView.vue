<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import {
  fetchShiguangReleases,
  formatDate,
  platformLabel,
  type ReleaseDto,
} from '../api'
import { SUPPORT_EMAIL } from '../content'

type State = 'loading' | 'ready' | 'failed'
const state = ref<State>('loading')
const releases = ref<ReleaseDto[]>([])

async function load() {
  state.value = 'loading'
  try {
    releases.value = await fetchShiguangReleases()
    state.value = 'ready'
  } catch {
    state.value = 'failed'
  }
}
onMounted(load)

const hasAny = computed(() => releases.value.length > 0)

function anchorId(r: ReleaseDto): string {
  return `v${r.version.replace(/\./g, '-')}-${r.platform}`
}

// 后台填写的纯文本日志：空行分段，以 - 或 • 开头的行渲染为列表。
// 没写就不渲染正文，不生成兜底文案（视觉稿 §6/§9）。
interface Block {
  type: 'p' | 'ul'
  lines: string[]
}
function parseChangelog(text: string): Block[] {
  const blocks: Block[] = []
  for (const chunk of (text || '').split(/\n{2,}/)) {
    const lines = chunk.split('\n').map((l) => l.trim()).filter(Boolean)
    if (lines.length === 0) continue
    if (lines.every((l) => l.startsWith('- ') || l.startsWith('• '))) {
      blocks.push({ type: 'ul', lines: lines.map((l) => l.slice(2)) })
    } else {
      blocks.push({ type: 'p', lines: [lines.join('')] })
    }
  }
  return blocks
}
</script>

<template>
  <div class="container">
    <div class="page-head">
      <h1 class="page-title">更新日志</h1>
      <p class="lead">每次更新改了什么，这里如实记。</p>
    </div>

    <div class="dynamic-zone">
      <noscript>
        <p style="color: var(--text-2)">更新记录需要 JavaScript 加载；开启后刷新本页即可。</p>
      </noscript>

      <div v-if="state === 'failed'" class="empty-state">
        <h2>更新记录暂时取不到</h2>
        <p>请稍后刷新；若持续如此，写信告诉我们：{{ SUPPORT_EMAIL }}</p>
        <button type="button" class="btn btn-ghost btn-medium" @click="load">重新加载</button>
      </div>

      <p v-else-if="state === 'ready' && !hasAny" style="color: var(--text-2)">
        还没有公开的更新记录。首个版本发布后，变更会记在这里。
      </p>

      <div v-else-if="state === 'ready'" class="timeline">
        <article
          v-for="(r, i) in releases"
          :id="anchorId(r)"
          :key="r.id"
          class="timeline-entry"
          :class="{ 'is-latest': i === 0 }"
        >
          <div class="timeline-date">{{ formatDate(r.publishedAt ?? r.createdAt) }}</div>
          <div class="timeline-body">
            <h2>
              {{ r.version }}
              <span class="badge badge-neutral">{{ platformLabel(r.platform) }}</span>
              <span v-if="i === 0" class="badge badge-status">最新</span>
            </h2>
            <div v-if="r.changelog" class="changelog-text">
              <template v-for="(block, bi) in parseChangelog(r.changelog)" :key="bi">
                <p v-if="block.type === 'p'">{{ block.lines[0] }}</p>
                <ul v-else>
                  <li v-for="(line, li) in block.lines" :key="li">{{ line }}</li>
                </ul>
              </template>
            </div>
          </div>
        </article>
      </div>
    </div>
  </div>
</template>
