<script setup lang="ts">
import { DISCLOSURES, SUPPORT_EMAIL } from '../content'
</script>

<template>
  <div class="container">
    <div class="page-head">
      <h1 class="page-title">隐私说明</h1>
      <p class="lead">加密的范围与边界、数据去向、网站收集什么——一页说清。</p>
    </div>

    <div class="reading">
      <h2>我们收集什么</h2>
      <p>
        这个网站只负责介绍时光并提供下载。<strong>网站不收集你的数据，时光没有账号体系，
        下载与使用都不需要注册。</strong>网站本身不设用户系统；你访问本站时，托管与网络服务商
        可能产生常规的访问日志，那不包含你的日记、口令或书籍内容。
      </p>

      <h2>数据存放在哪</h2>
      <p>
        日记、保险库条目、书籍与 SSH 凭据都保存在你设备的应用数据目录里，不经过我们的服务器。
        卸载应用或清除应用数据会一并删除这些数据，重要内容请用应用内的导出功能自行备份。
      </p>

      <h2>加密的范围与边界</h2>
      <div v-for="d in DISCLOSURES" :key="d.title" class="callout">
        <p style="margin: 0"><strong>{{ d.title }}。</strong>{{ d.body }}</p>
      </div>

      <h2>同步</h2>
      <p>
        <strong>WebDAV 日记同步为可选功能，只连接你自备的 WebDAV 服务器</strong>
        （坚果云、Nextcloud、群晖等）：日记正文以密文同步，标题、日期、心情、
        分类/标签名与附件原文件为明文，开启前应用内有逐项披露清单。
        保险库、小说与 SSH 凭据不同步。两台设备同时改同一篇时，
        以后同步的那台为准，另一版会被覆盖且无法恢复。
      </p>

      <h2>反馈邮箱会收到什么</h2>
      <p>
        你写信到 {{ SUPPORT_EMAIL }} 时，我们会收到你主动发送的内容，仅用于回复与改进产品。
        请不要在邮件里发送日记口令、保险库主口令或私钥——我们永远不会向你索要这些。
      </p>

      <h2>本页更新记录</h2>
      <p>2026-12-14：首版发布，与应用内披露口径一致。</p>
      <p>2026-12-16：WebDAV 日记同步上线，同步口径更新为上线版。</p>
    </div>
  </div>
</template>
