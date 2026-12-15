# Exportação PDF

O serviço [`SchedulePdfExportService`](../src/MultiScala.Infrastructure/SchedulePdfExportService.cs) gera as visões matriz e calendário sem depender de serviço remoto. A matriz usa códigos curtos para evitar transbordamento entre dias; horários detalhados aparecem no calendário/páginas de detalhe. O rascunho recebe marca PREVISÃO; a saída publicada utiliza projeção pública segura. A empresa pode fornecer um PNG, incorporado ao PDF quando disponível.

O smoke harness gerou PDFs, verificou assinatura `%PDF-1.4`, incorporação de PNG, quebra de nomes longos, páginas de calendário e recusa de rascunho na projeção pública. A integração via endpoint autenticado está descrita em [contrato da API](../src/MultiScala.Api/API_CONTRACT.md). Ainda falta inspeção visual/ impressão de todos os layouts, meses de diferentes durações, equipes extensas e ausência de corte/sobreposição; não alegar qualidade gráfica verificada antes disso.
