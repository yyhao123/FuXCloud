<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import {
  downloadHref,
  fetchShiguangReleases,
  formatDate,
  formatFileSize,
  platformLabel,
  type ReleaseDto,
} from '../api'
import { SUPPORT_EMAIL } from '../content'
import CopyButton from '../components/CopyButton.vue'

// 数据纪律：版本/大小/SHA 全部来自接口；空与失败都如实呈现（视觉稿 §9）。
type State = 'loading' | 'ready' | 'failed'
const state = ref<State>('loading')
const releases = ref<ReleaseDto[]>([])
const showAllHistory = ref(false)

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

function latestOf(platform: string): ReleaseDto | undefined {
  return releases.value.find((r) => r.platform === platform)
}
const android = computed(() => latestOf('android'))
const windows = computed(() => latestOf('windows-x64'))
const hasAny = computed(() => releases.value.length > 0)
const latestOverall = computed(() => releases.value[0])
const history = computed(() =>
  showAllHistory.value ? releases.value : releases.value.slice(0, 10),
)
</script>

<template>
  <div class="container">
    <div class="page-head">
      <h1 class="page-title">下载时光</h1>
      <p class="lead">无需注册，下载即用。安装包与校验和均来自官方发布。</p>
      <p v-if="state === 'ready' && latestOverall" class="mono" style="color: var(--text-2); margin: 12px 0 0">
        最新版本 {{ latestOverall.version }} · {{ formatDate(latestOverall.publishedAt ?? latestOverall.createdAt) }}
      </p>
    </div>

    <div class="dynamic-zone">
      <noscript>
        <div class="empty-state">
          <h2>版本信息需要 JavaScript 加载</h2>
          <p>开启 JavaScript 后刷新本页即可看到下载链接；也可以写信给我们。</p>
        </div>
      </noscript>

      <div v-if="state === 'failed'" class="empty-state">
        <h2>版本信息暂时取不到</h2>
        <p>请稍后刷新；若持续如此，写信告诉我们：{{ SUPPORT_EMAIL }}</p>
        <button type="button" class="btn btn-ghost btn-medium" @click="load">重新加载</button>
      </div>

      <div v-else-if="state === 'ready' && !hasAny" class="empty-state">
        <h2>首个公开版本准备中</h2>
        <p>安装包发布后会出现在这里。在此之前，如需试用请写信给我们。</p>
        <div class="copy-row">
          <a class="copy-text" :href="`mailto:${SUPPORT_EMAIL}`">{{ SUPPORT_EMAIL }}</a>
          <CopyButton :text="SUPPORT_EMAIL" />
        </div>
      </div>

      <div v-else-if="state === 'ready'" class="download-grid">
        <section class="card platform-panel" aria-label="Android 版">
          <h2>Android</h2>
          <p class="sysreq">Android 6.0 及以上（arm64）</p>
          <template v-if="android">
            <div class="version">{{ android.version }}</div>
            <p class="meta">
              {{ formatDate(android.publishedAt ?? android.createdAt) }}
              <template v-if="formatFileSize(android.fileSize)"> · {{ formatFileSize(android.fileSize) }}</template>
            </p>
            <a class="btn btn-primary btn-large" :href="downloadHref(android)">下载 APK</a>
            <div v-if="android.sha256" class="sha-row">
              <span class="sha-label">SHA-256</span>
              <span class="sha-value" :title="android.sha256">{{ android.sha256 }}</span>
              <CopyButton :text="android.sha256" />
            </div>
          </template>
          <p v-else class="panel-pending">Android 版准备中，发布后会出现在这里。</p>
        </section>

        <section class="card platform-panel" aria-label="Windows 版">
          <h2>Windows</h2>
          <p class="sysreq">Windows 10 / 11（64 位）</p>
          <template v-if="windows">
            <div class="version">{{ windows.version }}</div>
            <p class="meta">
              {{ formatDate(windows.publishedAt ?? windows.createdAt) }}
              <template v-if="formatFileSize(windows.fileSize)"> · {{ formatFileSize(windows.fileSize) }}</template>
            </p>
            <a class="btn btn-primary btn-large" :href="downloadHref(windows)">下载 Windows 版</a>
            <div v-if="windows.sha256" class="sha-row">
              <span class="sha-label">SHA-256</span>
              <span class="sha-value" :title="windows.sha256">{{ windows.sha256 }}</span>
              <CopyButton :text="windows.sha256" />
            </div>
          </template>
          <p v-else class="panel-pending">Windows 版准备中，发布后会出现在这里。</p>
        </section>
      </div>
    </div>

    <section class="install-notes">
      <h2>安装时你可能会看到</h2>
      <h3>Android</h3>
      <ol>
        <li>时光目前通过本站直接分发 APK，不在应用商店上架，系统会提示「未知来源」或要求允许浏览器安装应用——这是未上架商店的安装包的正常提示。</li>
        <li>继续之前，请核对下载文件的 SHA-256 与上方公布的一致。</li>
        <li>安装完成后即可打开使用，无需注册账号。</li>
      </ol>
      <h3>Windows</h3>
      <ol>
        <li>首次运行时 SmartScreen 可能提示「Windows 已保护你的电脑」，因为安装包尚未做代码签名。</li>
        <li>核对 SHA-256 一致后，点「更多信息」→「仍要运行」即可。</li>
      </ol>
    </section>

    <section v-if="state === 'ready' && hasAny" class="history">
      <h2>历史版本</h2>
      <table>
        <thead>
          <tr>
            <th>版本</th>
            <th>平台</th>
            <th>发布日期</th>
            <th class="num">大小</th>
            <th class="num">下载</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in history" :key="r.id">
            <td class="mono">{{ r.version }}</td>
            <td>{{ platformLabel(r.platform) }}</td>
            <td class="mono">{{ formatDate(r.publishedAt ?? r.createdAt) }}</td>
            <td class="num">{{ formatFileSize(r.fileSize) }}</td>
            <td class="num"><a :href="downloadHref(r)">下载</a></td>
          </tr>
        </tbody>
      </table>
      <button
        v-if="!showAllHistory && releases.length > 10"
        type="button"
        class="btn btn-text"
        style="margin-top: 16px"
        @click="showAllHistory = true"
      >
        显示全部
      </button>
    </section>

    <p style="color: var(--text-2); margin-top: 64px">
      每次更新改了什么，见<router-link to="/changelog" style="color: var(--amber); text-underline-offset: 3px">更新日志</router-link>。
      下载或安装遇到问题，写信给我们：{{ SUPPORT_EMAIL }}
    </p>
  </div>
</template>
