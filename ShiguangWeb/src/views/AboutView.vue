<script setup lang="ts">
import { SUPPORT_EMAIL, WEIBO_URL } from '../content'
import CopyButton from '../components/CopyButton.vue'
</script>

<template>
  <div class="container">
    <div class="page-head">
      <h1 class="page-title">关于时光</h1>
      <p class="lead">时光，装下你的日子。</p>
    </div>

    <div class="reading">
      <p>
        时光是本地优先的个人工具集，运行在 Android 与 Windows 上。它从加密日记开始：
        给你一个安静写字的地方——正文在本机加密，口令只有你知道。
      </p>
      <p>
        如今它还装下了密码保险库、SSH 终端与本地小说阅读。没有账号，没有云端——
        日记、口令、服务器凭据与书，都只存在你的设备上，也没有人靠你的数据做生意。
        每一件都遵循同一条原则：数据在你手里，边界说在前面。
        加密范围、记住解锁的强度、同步的状态，本站与应用内都如实写明，不夸大。
      </p>
      <p>记账在规划中，尚未开发。</p>

      <h2>联系</h2>
      <div class="card contact-card">
        <div class="contact-row">
          <span class="label">反馈邮箱</span>
          <a class="mono" :href="`mailto:${SUPPORT_EMAIL}`">{{ SUPPORT_EMAIL }}</a>
          <CopyButton :text="SUPPORT_EMAIL" />
        </div>
        <div class="contact-row">
          <span class="label">官方微博</span>
          <a v-if="WEIBO_URL" :href="WEIBO_URL">官方微博</a>
          <span v-else class="badge badge-neutral">筹备中</span>
        </div>
      </div>
      <p style="margin-top: 24px">
        问题、建议、想聊的功能，都可以写信。涉及口令与私钥的内容请不要发邮件——
        我们永远不会向你索要这些。
      </p>
    </div>
  </div>
</template>
