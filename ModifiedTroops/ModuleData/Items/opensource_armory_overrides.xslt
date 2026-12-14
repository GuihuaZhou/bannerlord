<?xml version="1.0" encoding="utf-8"?>
<!-- Remove only the original items replaced by the companion XML. -->
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
	<xsl:output omit-xml-declaration="yes"/>
	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()"/>
		</xsl:copy>
	</xsl:template>
	<xsl:template match="Item[@id='TV_sturgia_armor_f']"/>
	<xsl:template match="Item[@id='TV_sturgia_armor_f2']"/>
	<xsl:template match="Item[@id='TV_sturgia_armor_e']"/>
	<xsl:template match="Item[@id='TV_sturgia_armor_e2']"/>
	<xsl:template match="Item[@id='DZ_sturgia_armor_a']"/>
	<xsl:template match="Item[@id='DZ_sturgia_armor_a2']"/>
	<xsl:template match="Item[@id='DZ_sturgia_armor_a3']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_a2']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_d2']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_a']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_d']"/>
	<xsl:template match="Item[@id='AR_aserai_armor_t2']"/>
	<xsl:template match="Item[@id='tv_empire_armor_r2']"/>
	<xsl:template match="Item[@id='AR_aserai_armor_t']"/>
	<xsl:template match="Item[@id='AO_aserai_armor_b']"/>
	<xsl:template match="Item[@id='AO_aserai_armor_a']"/>
	<xsl:template match="Item[@id='AR_khuzait_armor_a']"/>
	<xsl:template match="Item[@id='TV_khuzait_armor_j']"/>
	<xsl:template match="Item[@id='TV_khuzait_armor_o']"/>
	<xsl:template match="Item[@id='AO_aserai_armor_c']"/>
	<xsl:template match="Item[@id='AO_aserai_armor_d']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_b2']"/>
	<xsl:template match="Item[@id='tv_aserai_lamellar_b']"/>
</xsl:stylesheet>
