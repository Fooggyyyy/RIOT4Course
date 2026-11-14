{{- define "delivery.name" -}}
{{- default .Chart.Name .Values.nameOverride | trunc 63 | trimSuffix "-" -}}
{{- end -}}

{{- define "delivery.fullname" -}}
{{- .Release.Namespace -}}
{{- end -}}

{{- define "delivery.labels" -}}
app: {{ include "delivery.name" . }}
app.kubernetes.io/name: {{ include "delivery.name" . }}
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end -}}

{{- define "delivery.selectorLabels" -}}
app: {{ include "delivery.name" . }}
{{- end -}}
