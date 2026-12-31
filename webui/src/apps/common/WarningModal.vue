<script setup>
import { onMounted, onUnmounted } from 'vue';
import IconAlertTriangle from '~icons/tabler/alert-triangle';
import IconX from '~icons/tabler/x';

const emit = defineEmits(['confirm', 'cancel']);
function onKey(e) {
  if (e.key === 'Escape') emit('cancel');
}
onMounted(() => window.addEventListener('keydown', onKey));
onUnmounted(() => window.removeEventListener('keydown', onKey));

defineProps({
  title: { type: String, default: '高危操作确认' },
  lead: { type: String, default: '' },
  detail: { type: String, default: '' },
  tag: { type: String, default: '' },
  cancelText: { type: String, default: '保持开启（推荐）' },
  confirmText: { type: String, default: '我已知晓风险，仍要关闭' },
});
</script>

<template>
  <div class="dlg-warn-mask" @click.self="emit('cancel')" @contextmenu.prevent>
    <div class="dlg-warn-box" role="alertdialog" aria-modal="true">
      <div class="dlg-warn-head">
        <IconAlertTriangle class="dlg-warn-icon" />
        <div class="dlg-warn-title">{{ title }}</div>
        <button class="dlg-warn-close" title="关闭" @click="emit('cancel')"><IconX /></button>
      </div>
      <div class="dlg-warn-body">
        <span v-if="tag" class="dlg-warn-tag">{{ tag }}</span>
        <p class="dlg-warn-lead">{{ lead }}</p>
        <p v-if="detail" class="dlg-warn-detail">{{ detail }}</p>
      </div>
      <div class="dlg-warn-actions">
        <button class="dlg-warn-btn safe" type="button" @click="emit('cancel')">{{ cancelText }}</button>
        <button class="dlg-warn-btn danger" type="button" @click="emit('confirm')">{{ confirmText }}</button>
      </div>
    </div>
  </div>
</template>
