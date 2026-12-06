export async function downloadDashboardPdf(
	element: HTMLElement,
	filename: string
): Promise<void> {
	const [{ default: html2canvas }, { jsPDF }] = await Promise.all([
		import("html2canvas"),
		import("jspdf"),
	]);
	const canvas = await html2canvas(element, {
		backgroundColor: "#ffffff",
		scale: 2,
		useCORS: true,
	});
	const pdf = new jsPDF("p", "mm", "a4");
	const margin = 10;
	const pageWidth = pdf.internal.pageSize.getWidth() - margin * 2;
	const pageHeight = pdf.internal.pageSize.getHeight() - margin * 2;
	const imageHeight = (canvas.height * pageWidth) / canvas.width;
	const pageCount = Math.ceil(imageHeight / pageHeight);
	const image = canvas.toDataURL("image/jpeg", 0.95);

	for (let page = 0; page < pageCount; page += 1) {
		if (page > 0) {
			pdf.addPage();
		}
		pdf.addImage(
			image,
			"JPEG",
			margin,
			margin - page * pageHeight,
			pageWidth,
			imageHeight,
			undefined,
			"FAST"
		);
	}

	pdf.save(filename);
}
